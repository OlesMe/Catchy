using System.Diagnostics;
using System.Text.Json;
using Microsoft.Playwright;

namespace Catchy.Sdk
{
    /// <summary>
    /// What a locator shows in the browser, read by a script of our own through Playwright's public API: the elements the
    /// locator resolves now go to the script, and it returns what it saw, in one round trip. The locator is resolved again
    /// on every read, so an element that was replaced is found.
    /// </summary>
    public static class PwBrowser
    {
        // Script given to Locator.EvaluateAllAsync: the elements, then the spec of what to read. A page's Content-Security-Policy
        // does not apply to it (Playwright evaluates it, the page does not).
        private const string ReadScript = @"(els, spec) => {
  const e = els[0];
  const out = value => ({ count: els.length, value });
  switch (spec.kind) {
    case 'count': return out(els.length);
    case 'texts': return out(els.map(x => spec.inner ? x.innerText : x.textContent));
  }
  if (!e) return out(null);
  switch (spec.kind) {
    case 'text': return out(spec.inner ? e.innerText : e.textContent);
    case 'value': return out(e.value ?? null);
    case 'values': return out(Array.from(e.selectedOptions ?? [], o => o.value));
    case 'attr': return out(e.getAttribute(spec.name));
    case 'class': return out(e.getAttribute('class'));
    case 'css': return out(getComputedStyle(e).getPropertyValue(spec.name));
    case 'id': return out(e.id);
    case 'prop': { const v = e[spec.name]; return out(typeof v === 'object' && v !== null ? JSON.stringify(v) : (v ?? null)); }
  }
  throw new Error('unknown kind ' + spec.kind);
}";

        /// <summary>What was read: how many elements the locator resolved and the value of the first (or of all, for a list).</summary>
        public readonly record struct Reading(int Count, JsonElement Value);

        /// <summary>Reads <paramref name="kind"/> (<c>text</c>, <c>texts</c>, <c>value</c>, <c>values</c>, <c>attr</c>, <c>class</c>, <c>css</c>, <c>id</c>, <c>prop</c>, <c>count</c>) of the elements <paramref name="locator"/> resolves now.</summary>
        public static async Task<Reading> ReadAsync(ILocator locator, string kind, string? name = null, bool innerText = false)
        {
            var result = await locator.EvaluateAllAsync<JsonElement>(ReadScript, new { kind, name, inner = innerText }).ConfigureAwait(false);
            return new Reading(result.GetProperty("count").GetInt32(), result.GetProperty("value").Clone());
        }

        /// <summary>The read kind that gives the value an <c>Expect</c> expression compares, or null when there is none to read.</summary>
        public static string? KindOf(string expression) => expression switch
        {
            "to.have.text" => "text",
            "to.have.text.array" => "texts",
            "to.have.value" => "value",
            "to.have.values" => "values",
            "to.have.attribute" or "to.have.attribute.value" => "attr",
            "to.have.class" or "to.contain.class" => "class",
            "to.have.css" => "css",
            "to.have.id" => "id",
            "to.have.count" => "count",
            "to.have.property" => "prop",
            _ => null,
        };

        // Catchy's element checks (src/BrowserScripts/element-checks.js), shared with the other browser integrations.
        private static readonly Lazy<string> ElementChecks = new(() =>
        {
            using var stream = typeof(PwBrowser).Assembly.GetManifestResourceStream("Catchy.BrowserScripts.element-checks.js")
                ?? throw new InvalidOperationException("The embedded script element-checks.js is missing from Catchy.Playwright.");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd().Trim();
        });

        /// <summary>
        /// What an element check reads and how it tests the value, in the browser: see <c>element-checks.js</c> for the kinds.
        /// <see cref="Custom"/> is a JavaScript function (<c>el =&gt; ...</c>) or expression for the read <c>custom</c>; it becomes
        /// part of the script's text, so the page's Content-Security-Policy does not apply to it.
        /// </summary>
        public sealed record ElementCheck(string Read, string Test)
        {
            public string? Name { get; init; }
            public string? Field { get; init; }
            public string? Text { get; init; }
            public double Number { get; init; }
            public double Tolerance { get; init; }
            public int Min { get; init; }
            public int Max { get; init; }
            public bool IgnoreCase { get; init; }
            public string? Custom { get; init; }
        }

        /// <summary>The last answer of the script: how many elements the locator resolved, whether the test held and the value it read.</summary>
        public readonly record struct ElementReading(int Count, bool Matches, JsonElement Received, string? Error);

        /// <summary>
        /// Runs <paramref name="check"/> on the elements <paramref name="locator"/> resolves until it holds (or, negated, does not)
        /// or the time is up. While one element is attached the browser waits for it, one round trip for the whole wait; when it
        /// is replaced, or there is no element yet, the locator is resolved again after a pause.
        /// </summary>
        public static async Task<(bool Passed, ElementReading Last, string? Error)> CheckElementsAsync(ILocator locator, ElementCheck check, bool isNot, float? timeoutMs)
        {
            ArgumentNullException.ThrowIfNull(locator);
            ArgumentNullException.ThrowIfNull(check);
            var script = check.Custom is null
                ? ElementChecks.Value
                : $"(els, spec) => ({ElementChecks.Value})(els, spec, el => {{ const f = ({check.Custom}); return typeof f === 'function' ? f(el) : f; }})";
            var polled = await PollAsync(
                async left =>
                {
                    var spec = new
                    {
                        read = check.Read, test = check.Test, name = check.Name, field = check.Field, text = check.Text,
                        number = check.Number, tolerance = check.Tolerance, min = check.Min, max = check.Max,
                        ignoreCase = check.IgnoreCase, not = isNot, waitMs = Math.Max(0, (int)left.TotalMilliseconds),
                    };
                    var r = await locator.EvaluateAllAsync<JsonElement>(script, spec).ConfigureAwait(false);
                    return new ElementReading(
                        r.GetProperty("count").GetInt32(),
                        r.GetProperty("matches").GetBoolean(),
                        r.TryGetProperty("received", out var received) ? received.Clone() : default,
                        r.TryGetProperty("error", out var error) ? error.GetString() : null);
                },
                reading => reading.Error is null ? reading.Matches : isNot,
                isNot, timeoutMs).ConfigureAwait(false);
            return (polled.Passed, polled.Last, polled.Error ?? polled.Last.Error);
        }

        /// <summary>A value <see cref="CheckElementsAsync"/> read, as text: null for none, a string as it is, anything else as JSON.</summary>
        public static string? TextOf(JsonElement value) => value.ValueKind switch
        {
            JsonValueKind.Undefined or JsonValueKind.Null => null,
            JsonValueKind.String => value.GetString(),
            _ => value.GetRawText(),
        };

        /// <summary>
        /// A check that polls <paramref name="read"/> from the test side, for what is not in the page (cookies of the context,
        /// frames, pages), until <paramref name="holds"/> accepts the value (or, negated, does not). The failure is
        /// <paramref name="describe"/> of the last value, then the last error of a read.
        /// </summary>
        public static CheckOperation Poll<T>(Func<Task<T>> read, Func<T, bool> holds, bool not, Func<float?> timeoutMs,
            Func<T?, string> describe, bool isSkipped)
        {
            (bool Passed, T? Last, string? Error) polled = default;
            return CheckOperation.Async(async () =>
            {
                polled = await PollAsync(_ => read(), holds, not, timeoutMs()).ConfigureAwait(false);
                return polled.Passed;
            }, () => describe(polled.Last) + Detail(polled.Error), isSkipped);
        }

        /// <summary>An error for the end of a failure message: on a line of its own, or nothing.</summary>
        public static string Detail(string? error) => string.IsNullOrWhiteSpace(error) ? "" : "\n" + error!.Trim();

        /// <summary>
        /// Polls <paramref name="read"/> (given the time left) until <paramref name="holds"/> says the expectation is met (or,
        /// negated, is not), or the time is up. Between reads it waits as Playwright does: 0, 20, 50, 100, 100, 500 ms. A read
        /// that fails (the page is navigating) counts as not met and is tried again; its error is kept for the message if the
        /// time runs out.
        /// </summary>
        internal static async Task<(bool Passed, T? Last, string? Error)> PollAsync<T>(Func<TimeSpan, Task<T>> read, Func<T, bool> holds, bool isNot, float? timeoutMs)
        {
            var timeout = TimeSpan.FromMilliseconds(timeoutMs ?? PwExpect.DefaultTimeoutMs);
            var clock = Stopwatch.StartNew();
            int[] pauses = [0, 20, 50, 100, 100, 500];
            T? last = default;
            string? error = null;
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    last = await read(timeout - clock.Elapsed).ConfigureAwait(false);
                    error = null;
                    if (holds(last) != isNot) return (true, last, null);
                }
                catch (PlaywrightException e)
                {
                    error = e.Message;
                }

                var left = timeout - clock.Elapsed;
                if (left <= TimeSpan.Zero) return (false, last, error);
                var pause = TimeSpan.FromMilliseconds(pauses[Math.Min(attempt, pauses.Length - 1)]);
                if (pause > left) pause = left;
                if (pause > TimeSpan.Zero) await Task.Delay(pause).ConfigureAwait(false);
            }
        }
    }
}
