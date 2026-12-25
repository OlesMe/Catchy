using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Catchy.Sdk
{
    /// <summary>An expected text for <see cref="PwExpect"/>: a string or a pattern, as Playwright's <c>Expect</c> takes it.</summary>
    public sealed class PwExpectedText
    {
        public string? Text { get; init; }
        public Regex? Pattern { get; init; }
        public bool MatchSubstring { get; init; }
        public bool NormalizeWhiteSpace { get; init; }
        public bool? IgnoreCase { get; init; }
    }

    /// <summary>What <see cref="PwExpect"/> evaluates for one expression.</summary>
    public sealed class PwExpectOptions
    {
        public bool IsNot { get; init; }
        /// <summary>The time to wait; null is Playwright's default for <c>Expect</c> (5 seconds unless <c>Assertions.SetDefaultExpectTimeout</c> changed it).</summary>
        public float? TimeoutMs { get; init; }
        public IReadOnlyList<PwExpectedText>? ExpectedText { get; init; }
        public float? ExpectedNumber { get; init; }
        /// <summary>A value compared in the browser (<c>to.have.property</c>), or the template of <c>to.match.aria</c>.</summary>
        public object? ExpectedValue { get; init; }
        public object? ExpressionArg { get; init; }
        public bool UseInnerText { get; init; }
    }

    /// <summary>
    /// The answer to an expectation: whether it held (<see cref="Passed"/>), and when it did not, the value the browser had
    /// (<see cref="Received"/>, when there is one to read) and Playwright's own message.
    /// </summary>
    public sealed record PwExpectResult(bool Matches, bool IsNot, object? Received, IReadOnlyList<string> Log, string? ErrorMessage)
    {
        /// <summary>Whether <see cref="Received"/> was read: a state such as visible has no value to show.</summary>
        public bool ReceivedKnown { get; init; }

        /// <summary>Whether the expectation held: a negated one (<see cref="PwExpectOptions.IsNot"/>) is reported as not matched when it holds.</summary>
        public bool Passed => Matches != IsNot;
    }

    /// <summary>
    /// Playwright's <c>Expect</c> without its exception: the expression (<c>"to.be.visible"</c>, <c>"to.have.text"</c>,
    /// <c>"to.have.property"</c>, ...) is evaluated by the public <c>Assertions.Expect</c>, which waits in the way Playwright does
    /// and resolves the locator again on every attempt, and the result says whether it held. When it did not, the value the
    /// browser had is read by one script of our own (<see cref="PwBrowser"/>) for a message of the caller's own and for soft mode.
    /// </summary>
    /// <remarks>
    /// Only Playwright's public API is used, so a Playwright version needs nothing from this package. Text that is compared as it
    /// is (<c>NormalizeWhiteSpace</c> false), which <c>Expect</c> cannot do for text, is read by our script and compared here.
    /// </remarks>
    public static class PwExpect
    {
        /// <summary>Playwright's expect timeout when nothing sets one; used by the checks that poll. <c>Assertions.SetDefaultExpectTimeout</c> cannot be read.</summary>
        public const float DefaultTimeoutMs = 5000;

        /// <summary>Evaluates <paramref name="expression"/> for <paramref name="locator"/>.</summary>
        public static async Task<PwExpectResult> OnLocatorAsync(ILocator locator, string expression, PwExpectOptions options)
        {
            ArgumentNullException.ThrowIfNull(locator);
            ArgumentNullException.ThrowIfNull(options);
            if (expression == "to.have.text" && options.ExpectedText is [{ NormalizeWhiteSpace: false } raw])
                return await RawTextAsync(locator, raw, options).ConfigureAwait(false);

            try
            {
                await Assert(Assertions.Expect(locator), expression, options).ConfigureAwait(false);
                return Result(options, passed: true, received: null, known: false, error: null);
            }
            catch (PlaywrightException e)
            {
                var kind = PwBrowser.KindOf(expression);
                if (kind is null) return Result(options, passed: false, received: null, known: false, error: e.Message);
                try
                {
                    var read = await PwBrowser.ReadAsync(locator, kind, options.ExpressionArg as string, options.UseInnerText).ConfigureAwait(false);
                    return Result(options, passed: false, received: read.Value, known: true, error: e.Message);
                }
                catch (PlaywrightException)
                {
                    return Result(options, passed: false, received: null, known: false, error: e.Message);
                }
            }
        }

        /// <summary>
        /// Evaluates <paramref name="expression"/> (<c>to.have.title</c> or <c>to.have.url</c>) for <paramref name="frame"/>. A page's
        /// main frame goes through <c>Expect</c> on the page, which also resolves a relative URL against the base URL of its context;
        /// a child frame is polled here, and its URL is compared as it is.
        /// </summary>
        public static async Task<PwExpectResult> OnFrameAsync(IFrame frame, string expression, PwExpectOptions options)
        {
            ArgumentNullException.ThrowIfNull(frame);
            ArgumentNullException.ThrowIfNull(options);
            if (expression is not ("to.have.title" or "to.have.url")) throw new NotSupportedException($"PwExpect does not evaluate '{expression}' on a frame.");
            var expected = options.ExpectedText is [var one] ? one : throw new ArgumentException("A title or a URL needs one expected text.", nameof(options));
            Func<Task<string>> current = expression == "to.have.title" ? frame.TitleAsync : () => Task.FromResult(frame.Url);

            if (frame.ParentFrame is null)
            {
                try
                {
                    await AssertPage(Assertions.Expect(frame.Page), expression, expected, options).ConfigureAwait(false);
                    return Result(options, passed: true, received: null, known: false, error: null);
                }
                catch (PlaywrightException e)
                {
                    return Result(options, passed: false, received: await TryAsync(current).ConfigureAwait(false), known: true, error: e.Message);
                }
            }

            var polled = await PwBrowser.PollAsync(_ => current(), text => Holds(text, expected, normalize: expression == "to.have.title"), options.IsNot, options.TimeoutMs).ConfigureAwait(false);
            return Result(options, polled.Passed, polled.Last, known: true, polled.Error);
        }

        /// <summary>A received value as text for a message (a string as it is, anything else as JSON).</summary>
        public static string Format(object? received) => received switch
        {
            null => "null",
            JsonElement { ValueKind: JsonValueKind.String } s => s.GetString() ?? "",
            JsonElement e => e.GetRawText(),
            _ => received.ToString() ?? "",
        };

        /// <summary>
        /// The failure: <paramref name="message"/> (<c>"Locator expected to be visible"</c>, negated for <paramref name="isNot"/>)
        /// with the expected and received values when there is an expected one and a received one was read, then the call log of
        /// Playwright's own message (all of it when it has no call log).
        /// </summary>
        public static string FailureMessage(string message, bool isNot, object? expected, PwExpectResult? result)
        {
            if (isNot) message = message.Replace("expected to", "expected not to");
            if (expected is not null && result is { ReceivedKnown: true })
                return $"{message} '{FormatExpected(expected)}'\nBut was: '{Format(result.Received)}'{Detail(result.ErrorMessage)}";
            return $"{message}{Detail(result?.ErrorMessage)}".Trim();
        }

        // The part of Playwright's message that is not ours: what it did while it waited. Its first lines differ between versions.
        private static string Detail(string? error)
        {
            if (string.IsNullOrWhiteSpace(error)) return "";
            var at = error.IndexOf("Call log:", StringComparison.Ordinal);
            return "\n" + (at >= 0 ? error[at..] : error).TrimEnd();
        }

        private static string FormatExpected(object expected) => expected switch
        {
            string s => s,
            Regex r => r.ToString(),
            System.Collections.IEnumerable items => "[" + string.Join(", ", items.Cast<object>().Select(i => $"'{i}'")) + "]",
            _ => expected.ToString() ?? "",
        };

        private static PwExpectResult Result(PwExpectOptions o, bool passed, object? received, bool known, string? error)
            => new(passed != o.IsNot, o.IsNot, received, [], error) { ReceivedKnown = known };

        private static async Task<string?> TryAsync(Func<Task<string>> read)
        {
            try { return await read().ConfigureAwait(false); }
            catch (PlaywrightException) { return null; }
        }

        // Text compared as it is: Expect always normalizes white space in text, so the script reads it and the comparison is here.
        private static async Task<PwExpectResult> RawTextAsync(ILocator locator, PwExpectedText expected, PwExpectOptions options)
        {
            var polled = await PwBrowser.PollAsync(
                async _ => await PwBrowser.ReadAsync(locator, "text", innerText: options.UseInnerText).ConfigureAwait(false),
                reading => reading.Count == 1 && reading.Value.ValueKind == JsonValueKind.String && Holds(reading.Value.GetString()!, expected, normalize: false),
                options.IsNot, options.TimeoutMs).ConfigureAwait(false);
            var error = polled.Error ?? (polled.Last.Count > 1 ? $"strict mode violation: the locator resolved to {polled.Last.Count} elements" : null);
            return Result(options, polled.Passed, polled.Last.Value.ValueKind == JsonValueKind.Undefined ? null : polled.Last.Value, known: true, error);
        }

        private static bool Holds(string text, PwExpectedText expected, bool normalize)
        {
            if (normalize) text = Regex.Replace(text, @"\s+", " ").Trim();
            if (expected.Pattern is { } pattern) return pattern.IsMatch(text);
            var comparison = expected.IgnoreCase == true ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var wanted = normalize ? Regex.Replace(expected.Text ?? "", @"\s+", " ").Trim() : expected.Text ?? "";
            return expected.MatchSubstring ? text.Contains(wanted, comparison) : string.Equals(text, wanted, comparison);
        }

        // ---- Expect, by the public API

        private static Task Assert(ILocatorAssertions positive, string expression, PwExpectOptions o)
        {
            var e = o.IsNot ? positive.Not : positive;
            var t = o.TimeoutMs;
            var texts = o.ExpectedText;
            return expression switch
            {
                "to.be.visible" => e.ToBeVisibleAsync(new() { Timeout = t }),
                "to.be.hidden" => e.ToBeHiddenAsync(new() { Timeout = t }),
                "to.be.attached" => e.ToBeAttachedAsync(new() { Timeout = t }),
                "to.be.enabled" => e.ToBeEnabledAsync(new() { Timeout = t }),
                "to.be.disabled" => e.ToBeDisabledAsync(new() { Timeout = t }),
                "to.be.editable" => e.ToBeEditableAsync(new() { Timeout = t }),
                "to.be.empty" => e.ToBeEmptyAsync(new() { Timeout = t }),
                "to.be.focused" => e.ToBeFocusedAsync(new() { Timeout = t }),
                "to.be.checked" => e.ToBeCheckedAsync(new() { Timeout = t, Checked = CheckedOf(o.ExpectedValue) }),
                "to.be.in.viewport" => e.ToBeInViewportAsync(new() { Timeout = t, Ratio = o.ExpectedNumber }),
                "to.have.text" => Text(e, One(texts), o),
                "to.have.text.array" => e.ToHaveTextAsync(Strings(texts), new() { Timeout = t, IgnoreCase = One(texts).IgnoreCase, UseInnerText = o.UseInnerText }),
                "to.have.value" => Value(e, One(texts), t),
                "to.have.values" => e.ToHaveValuesAsync(Strings(texts), new() { Timeout = t }),
                "to.have.attribute.value" => Attribute(e, Arg(o), One(texts), t),
                "to.have.attribute" => e.ToHaveAttributeAsync(Arg(o), new Regex(".*", RegexOptions.Singleline), new() { Timeout = t }),
                "to.have.class" => One(texts).Pattern is { } classPattern ? e.ToHaveClassAsync(classPattern, new() { Timeout = t }) : e.ToHaveClassAsync(One(texts).Text!, new() { Timeout = t }),
                "to.contain.class" => e.ToContainClassAsync(One(texts).Text!, new() { Timeout = t }),
                "to.have.css" => One(texts).Pattern is { } cssPattern ? e.ToHaveCSSAsync(Arg(o), cssPattern, new() { Timeout = t }) : e.ToHaveCSSAsync(Arg(o), One(texts).Text!, new() { Timeout = t }),
                "to.have.id" => One(texts).Pattern is { } idPattern ? e.ToHaveIdAsync(idPattern, new() { Timeout = t }) : e.ToHaveIdAsync(One(texts).Text!, new() { Timeout = t }),
                "to.have.count" => e.ToHaveCountAsync((int)(o.ExpectedNumber ?? throw new ArgumentException("A count needs ExpectedNumber.", nameof(o))), new() { Timeout = t }),
                "to.have.property" => e.ToHaveJSPropertyAsync(Arg(o), o.ExpectedValue!, new() { Timeout = t }),
                "to.have.role" => e.ToHaveRoleAsync(Enum.Parse<AriaRole>(One(texts).Text!, ignoreCase: true), new() { Timeout = t }),
                "to.have.accessible.name" => One(texts).Pattern is { } namePattern ? e.ToHaveAccessibleNameAsync(namePattern, new() { Timeout = t }) : e.ToHaveAccessibleNameAsync(One(texts).Text!, new() { Timeout = t, IgnoreCase = One(texts).IgnoreCase }),
                "to.have.accessible.description" => One(texts).Pattern is { } descriptionPattern ? e.ToHaveAccessibleDescriptionAsync(descriptionPattern, new() { Timeout = t }) : e.ToHaveAccessibleDescriptionAsync(One(texts).Text!, new() { Timeout = t, IgnoreCase = One(texts).IgnoreCase }),
                "to.have.accessible.error.message" => e.ToHaveAccessibleErrorMessageAsync(One(texts).Text!, new() { Timeout = t }),
                "to.match.aria" => e.ToMatchAriaSnapshotAsync((string)o.ExpectedValue!, new() { Timeout = t }),
                _ => throw new NotSupportedException($"PwExpect does not evaluate '{expression}'."),
            };
        }

        private static Task AssertPage(IPageAssertions positive, string expression, PwExpectedText x, PwExpectOptions o)
        {
            var e = o.IsNot ? positive.Not : positive;
            if (expression == "to.have.title")
                return x.Pattern is { } titlePattern ? e.ToHaveTitleAsync(titlePattern, new() { Timeout = o.TimeoutMs })
                    : x.IgnoreCase == true ? e.ToHaveTitleAsync(AsPattern(x), new() { Timeout = o.TimeoutMs })
                    : e.ToHaveTitleAsync(x.Text!, new() { Timeout = o.TimeoutMs });
            return x.Pattern is { } urlPattern ? e.ToHaveURLAsync(urlPattern, new() { Timeout = o.TimeoutMs })
                : e.ToHaveURLAsync(x.Text!, new() { Timeout = o.TimeoutMs, IgnoreCase = x.IgnoreCase });
        }

        private static Task Text(ILocatorAssertions e, PwExpectedText x, PwExpectOptions o)
        {
            if (x.MatchSubstring)
            {
                var contain = new LocatorAssertionsToContainTextOptions { Timeout = o.TimeoutMs, UseInnerText = o.UseInnerText, IgnoreCase = x.IgnoreCase };
                return x.Pattern is { } p ? e.ToContainTextAsync(p, contain) : e.ToContainTextAsync(x.Text!, contain);
            }

            var have = new LocatorAssertionsToHaveTextOptions { Timeout = o.TimeoutMs, UseInnerText = o.UseInnerText, IgnoreCase = x.IgnoreCase };
            return x.Pattern is { } pattern ? e.ToHaveTextAsync(pattern, have) : e.ToHaveTextAsync(x.Text!, have);
        }

        // A value is compared as it is; Expect's value check has no option for case, so a comparison that ignores it, or a substring, is a pattern.
        private static Task Value(ILocatorAssertions e, PwExpectedText x, float? timeout)
            => x.Pattern is null && x.IgnoreCase != true && !x.MatchSubstring
                ? e.ToHaveValueAsync(x.Text!, new() { Timeout = timeout })
                : e.ToHaveValueAsync(AsPattern(x), new() { Timeout = timeout });

        private static Task Attribute(ILocatorAssertions e, string name, PwExpectedText x, float? timeout)
            => x.Pattern is { } pattern
                ? e.ToHaveAttributeAsync(name, pattern, new() { Timeout = timeout })
                : e.ToHaveAttributeAsync(name, x.Text!, new() { Timeout = timeout, IgnoreCase = x.IgnoreCase });

        private static Regex AsPattern(PwExpectedText x)
            => x.Pattern ?? new Regex(
                (x.MatchSubstring ? "" : "^") + Regex.Escape(x.Text ?? "") + (x.MatchSubstring ? "" : "$"),
                x.IgnoreCase == true ? RegexOptions.IgnoreCase : RegexOptions.None);

        private static PwExpectedText One(IReadOnlyList<PwExpectedText>? texts)
            => texts is { Count: > 0 } ? texts[0] : throw new ArgumentException("The expression needs an expected text.", nameof(texts));

        private static List<string> Strings(IReadOnlyList<PwExpectedText>? texts)
            => (texts ?? throw new ArgumentException("The expression needs expected texts.", nameof(texts))).Select(t => t.Text ?? "").ToList();

        private static string Arg(PwExpectOptions o)
            => o.ExpressionArg as string ?? throw new ArgumentException("The expression needs its name in ExpressionArg.", nameof(o));

        private static bool? CheckedOf(object? value)
            => value is IDictionary<string, object> d && d.TryGetValue("checked", out var c) && c is bool b ? b : null;
    }
}