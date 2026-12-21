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

        /// <summary>
        /// Polls <paramref name="read"/> until <paramref name="holds"/> says the expectation is met (or, negated, is not), or the
        /// time is up. Between reads it waits as Playwright does: 0, 20, 50, 100, 100, 500 ms. A read that fails (the page is
        /// navigating) counts as not met and is tried again; its error is kept for the message if the time runs out.
        /// </summary>
        internal static async Task<(bool Passed, T? Last, string? Error)> PollAsync<T>(Func<Task<T>> read, Func<T, bool> holds, bool isNot, float? timeoutMs)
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
                    last = await read().ConfigureAwait(false);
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