using System.Runtime.CompilerServices;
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

    /// <summary>What <see cref="PwExpect"/> passes to Playwright's <c>Expect</c> for one expression.</summary>
    public sealed class PwExpectOptions
    {
        public bool IsNot { get; init; }
        public float? TimeoutMs { get; init; }
        public IReadOnlyList<PwExpectedText>? ExpectedText { get; init; }
        public float? ExpectedNumber { get; init; }
        /// <summary>A value compared in the browser (<c>to.have.property</c>), serialized the way Playwright serializes it.</summary>
        public object? ExpectedValue { get; init; }
        public object? ExpressionArg { get; init; }
        public bool UseInnerText { get; init; }
    }

    /// <summary>
    /// Playwright's answer to an expectation: whether it matched, the value the browser had, and the call log. The
    /// browser waited for it (re-resolving the locator) up to the timeout.
    /// </summary>
    public sealed record PwExpectResult(bool Matches, bool IsNot, object? Received, IReadOnlyList<string> Log, string? ErrorMessage)
    {
        /// <summary>Whether the expectation held: Playwright reports a negated one (<see cref="PwExpectOptions.IsNot"/>) as not matched when it holds.</summary>
        public bool Passed => Matches != IsNot;
    }

    /// <summary>
    /// Playwright's <c>Expect</c> without its exception: the expression (<c>"to.be.visible"</c>, <c>"to.have.text"</c>,
    /// <c>"to.have.property"</c>, ...) is evaluated inside the browser, which waits and re-resolves the locator, and the
    /// result comes back with the value the browser saw, for a message of the caller's own and for soft mode.
    /// </summary>
    /// <remarks>
    /// The path is internal to Playwright (<c>Locator.ExpectAsync</c>, <c>Frame.ExpectAsync</c>, <c>FrameExpectOptions</c>,
    /// <c>FrameExpectResult</c>) and is reached through <c>UnsafeAccessor</c>: the members are named in the code and
    /// resolved by the runtime when they are first called, without reflection. A Playwright version without one of them
    /// fails with a message naming the member instead of falling back to something else. Needs .NET 10, which can name
    /// types that are not visible to the compiler.
    /// </remarks>
    public static class PwExpect
    {
        /// <summary>
        /// Throws when the installed Playwright lacks a member of the internal Expect path that needs no browser (the
        /// options, the expected text, the result, the static helpers); for a test that guards the binding. The two
        /// <c>ExpectAsync</c> calls and the task's result are reached when a browser runs.
        /// </summary>
        public static void EnsureAvailable() => Bound(() =>
        {
            var text = Internals.NewText();
            Internals.SetString(text, "a");
            Internals.SetRegexSource(text, "a");
            Internals.SetRegexFlags(text, "i");
            Internals.SetMatchSubstring(text, true);
            Internals.SetIgnoreCase(text, true);
            Internals.SetNormalizeWhiteSpace(text, true);

            var options = Internals.NewOptions();
            Internals.SetIsNot(options, false);
            Internals.SetTimeout(options, 1f);
            Internals.SetExpectedNumber(options, 1f);
            Internals.SetExpectedValue(options, Internals.SerializedArgument(null, "a"));
            Internals.SetExpressionArg(options, "a");
            Internals.SetUseInnerText(options, false);
            Internals.SetExpectedText(options, TextArray([text]));

            var result = Internals.NewResult();
            Internals.SetMatches(result, true);
            Internals.SetReceived(result, "a");
            Internals.SetLog(result, ["a"]);
            Internals.SetErrorMessage(result, "a");
            _ = ReadResult(result, false);

            _ = DefaultTimeoutMs;
            _ = UrlAgainstBase("http://localhost", "/");
            return 0;
        });

        /// <summary>Evaluates <paramref name="expression"/> for <paramref name="locator"/>; <paramref name="title"/> names the call in the trace.</summary>
        public static async Task<PwExpectResult> OnLocatorAsync(ILocator locator, string expression, PwExpectOptions options, string? title = null)
        {
            RequirePlaywright(locator, "Microsoft.Playwright.Core.Locator", nameof(locator), "a locator");
            var task = Bound(() => Internals.LocatorExpect(locator, expression, Options(options), title));
            return await ResultAsync(task, options.IsNot).ConfigureAwait(false);
        }

        /// <summary>
        /// Evaluates <paramref name="expression"/> in <paramref name="frame"/>, for the element <paramref name="selector"/>
        /// selects, or for the frame itself (<c>to.have.title</c>, <c>to.have.url</c>) when it is null.
        /// </summary>
        public static async Task<PwExpectResult> OnFrameAsync(IFrame frame, string? selector, string expression, PwExpectOptions options)
        {
            RequirePlaywright(frame, "Microsoft.Playwright.Core.Frame", nameof(frame), "a frame");
            var task = Bound(() => Internals.FrameExpect(frame, selector, expression, Options(options)));
            return await ResultAsync(task, options.IsNot).ConfigureAwait(false);
        }

        /// <summary>A received value as text for a message (a string as it is, anything else as JSON).</summary>
        public static string Format(object? received) => received switch
        {
            null => "null",
            System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.String } s => s.GetString() ?? "",
            System.Text.Json.JsonElement e => e.GetRawText(),
            _ => received.ToString() ?? "",
        };

        /// <summary>Playwright's expect timeout when the chain sets none (<c>Assertions.SetDefaultExpectTimeout</c>, 5 seconds by default).</summary>
        public static float DefaultTimeoutMs => Bound(() => Internals.DefaultTimeout(null));

        /// <summary>The base URL <paramref name="context"/> was created with (<c>BaseURL</c> in its options), or null.</summary>
        public static string? BaseUrlOf(IBrowserContext context)
        {
            RequirePlaywright(context, "Microsoft.Playwright.Core.BrowserContext", nameof(context), "a browser context");
            return Bound(() => Internals.BaseUrl(context));
        }

        /// <summary><paramref name="url"/> resolved against a context's base URL, as Playwright's <c>ToHaveURLAsync</c> resolves it.</summary>
        public static string UrlAgainstBase(string? baseUrl, string url) => Bound(() => Internals.ConstructUrl(null, baseUrl, url));

        /// <summary>
        /// The failure in Playwright's own wording: <paramref name="message"/> (<c>"Locator expected to be visible"</c>,
        /// negated for <paramref name="isNot"/>), the expected and received values when there is an expected one, and the
        /// call log.
        /// </summary>
        public static string FailureMessage(string message, bool isNot, object? expected, PwExpectResult? result)
        {
            if (isNot) message = message.Replace("expected to", "expected not to");
            if (result?.ErrorMessage is { } error) message += "\n" + error;
            var log = result?.Log is { Count: > 0 } lines ? "\nCall log:\n" + string.Join("\n", lines) : "";
            var text = expected is null
                ? $"{message} {log}"
                : $"{message} '{FormatExpected(expected)}'\nBut was: '{Format(result?.Received)}' {log}";
            return text.Trim();
        }

        private static string FormatExpected(object expected) => expected switch
        {
            string s => s,
            Regex r => r.ToString(),
            System.Collections.IEnumerable items => "[" + string.Join(", ", items.Cast<object>().Select(i => $"'{i}'")) + "]",
            _ => expected.ToString() ?? "",
        };

        // An accessor does not check the type of the object it is given, so an object that is not Playwright's own (an
        // implementation of the interface written for a test) is refused before any accessor sees it.
        private static void RequirePlaywright(object target, string typeName, string parameter, string what)
        {
            var type = target.GetType();
            if (type.FullName != typeName || type.Assembly != typeof(IPage).Assembly)
                throw new ArgumentException($"PwExpect needs {what} created by Playwright, not {type.FullName}.", parameter);
        }

        // A member of Playwright's internal API that the installed version lacks surfaces when its accessor is first
        // called; the message names the member and the version.
        private static T Bound<T>(Func<T> use)
        {
            try
            {
                return use();
            }
            catch (Exception e) when (e is MissingMemberException or TypeLoadException)
            {
                throw new InvalidOperationException(
                    "Catchy.Playwright waits through Playwright's internal Expect API, and Microsoft.Playwright " +
                    $"{typeof(IPage).Assembly.GetName().Version} does not match it: {e.Message} " +
                    "This Playwright version is not supported by this Catchy.Playwright version yet.", e);
            }
        }

        private static object Options(PwExpectOptions o)
        {
            var target = Internals.NewOptions();
            Internals.SetIsNot(target, o.IsNot);
            Internals.SetTimeout(target, o.TimeoutMs);
            if (o.ExpectedText is { } texts) Internals.SetExpectedText(target, TextArray(texts.Select(Text).ToList()));
            if (o.ExpectedNumber is { } number) Internals.SetExpectedNumber(target, number);
            if (o.ExpectedValue is not null) Internals.SetExpectedValue(target, Internals.SerializedArgument(null, o.ExpectedValue));
            if (o.ExpressionArg is not null) Internals.SetExpressionArg(target, o.ExpressionArg);
            Internals.SetUseInnerText(target, o.UseInnerText);
            return target;
        }

        private static object Text(PwExpectedText t)
        {
            var value = Internals.NewText();
            if (t.Pattern is { } pattern)
            {
                Internals.SetRegexSource(value, pattern.ToString());
                Internals.SetRegexFlags(value, RegexFlags(pattern.Options));
            }
            else
            {
                Internals.SetString(value, t.Text);
            }
            Internals.SetMatchSubstring(value, t.MatchSubstring);
            Internals.SetNormalizeWhiteSpace(value, t.NormalizeWhiteSpace);
            Internals.SetIgnoreCase(value, t.IgnoreCase);
            return value;
        }

        // The array of Playwright's own text type, which the options hold: its element type is the one of its elements.
        private static Array TextArray(IReadOnlyList<object> texts)
        {
            var array = Array.CreateInstance(texts[0].GetType(), texts.Count);
            for (int i = 0; i < texts.Count; i++) array.SetValue(texts[i], i);
            return array;
        }

        // The JavaScript flags for a .NET pattern, as Playwright's own conversion gives them.
        private static string RegexFlags(RegexOptions options)
            => (options.HasFlag(RegexOptions.IgnoreCase) ? "i" : "")
             + (options.HasFlag(RegexOptions.Singleline) ? "s" : "")
             + (options.HasFlag(RegexOptions.Multiline) ? "m" : "");

        private static async Task<PwExpectResult> ResultAsync(object expectTask, bool isNot)
        {
            var task = (Task)expectTask;
            await task.ConfigureAwait(false);
            // The task is a Task<FrameExpectResult>, a type that cannot be named here. Task<T> for any reference type T
            // shares its code, so the finished task is read as a Task<object>, which yields the same result object.
            var result = Unsafe.As<Task<object>>(task).Result;
            return Bound(() => ReadResult(result, isNot));
        }

        private static PwExpectResult ReadResult(object result, bool isNot) => new(
            Internals.Matches(result),
            isNot,
            Internals.Received(result),
            Internals.Log(result) ?? [],
            Internals.ErrorMessage(result));

        // The members of Playwright's internal Expect path, named as the runtime resolves them (UnsafeAccessor): a type
        // the compiler cannot see is given by name, and passed as an object.
        private static class Internals
        {
            private const string Assembly = "Microsoft.Playwright";
            private const string Options = "Microsoft.Playwright.Transport.Protocol.FrameExpectOptions, " + Assembly;
            private const string TextValue = "Microsoft.Playwright.Transport.Protocol.ExpectedTextValue, " + Assembly;
            private const string TextValues = "Microsoft.Playwright.Transport.Protocol.ExpectedTextValue[], " + Assembly;
            private const string Result = "Microsoft.Playwright.Transport.Protocol.FrameExpectResult, " + Assembly;
            private const string ResultTask = "System.Threading.Tasks.Task`1[[Microsoft.Playwright.Transport.Protocol.FrameExpectResult, " + Assembly + "]], System.Private.CoreLib";
            private const string LocatorType = "Microsoft.Playwright.Core.Locator, " + Assembly;
            private const string FrameType = "Microsoft.Playwright.Core.Frame, " + Assembly;
            private const string ContextType = "Microsoft.Playwright.Core.BrowserContext, " + Assembly;
            private const string AssertionsBase = "Microsoft.Playwright.Core.AssertionsBase, " + Assembly;
            private const string ScriptsHelper = "Microsoft.Playwright.Core.ScriptsHelper, " + Assembly;
            private const string UrlMatch = "Microsoft.Playwright.Helpers.URLMatch, " + Assembly;

            // Locator.ExpectAsync(expression, options, title) and Frame.ExpectAsync(selector, expression, options)
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ExpectAsync")]
            [return: UnsafeAccessorType(ResultTask)]
            public static extern object LocatorExpect([UnsafeAccessorType(LocatorType)] object locator, string expression, [UnsafeAccessorType(Options)] object options, string? title);

            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ExpectAsync")]
            [return: UnsafeAccessorType(ResultTask)]
            public static extern object FrameExpect([UnsafeAccessorType(FrameType)] object frame, string? selector, string expression, [UnsafeAccessorType(Options)] object options);

            // FrameExpectOptions
            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            [return: UnsafeAccessorType(Options)]
            public static extern object NewOptions();
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_IsNot")] public static extern void SetIsNot([UnsafeAccessorType(Options)] object o, bool value);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_Timeout")] public static extern void SetTimeout([UnsafeAccessorType(Options)] object o, float? value);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_ExpectedText")] public static extern void SetExpectedText([UnsafeAccessorType(Options)] object o, [UnsafeAccessorType(TextValues)] object value);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_ExpectedNumber")] public static extern void SetExpectedNumber([UnsafeAccessorType(Options)] object o, float value);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_ExpectedValue")] public static extern void SetExpectedValue([UnsafeAccessorType(Options)] object o, object? value);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_ExpressionArg")] public static extern void SetExpressionArg([UnsafeAccessorType(Options)] object o, object? value);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_UseInnerText")] public static extern void SetUseInnerText([UnsafeAccessorType(Options)] object o, bool value);

            // ExpectedTextValue
            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            [return: UnsafeAccessorType(TextValue)]
            public static extern object NewText();
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_String")] public static extern void SetString([UnsafeAccessorType(TextValue)] object t, string? value);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_RegexSource")] public static extern void SetRegexSource([UnsafeAccessorType(TextValue)] object t, string? value);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_RegexFlags")] public static extern void SetRegexFlags([UnsafeAccessorType(TextValue)] object t, string? value);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_MatchSubstring")] public static extern void SetMatchSubstring([UnsafeAccessorType(TextValue)] object t, bool? value);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_IgnoreCase")] public static extern void SetIgnoreCase([UnsafeAccessorType(TextValue)] object t, bool? value);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_NormalizeWhiteSpace")] public static extern void SetNormalizeWhiteSpace([UnsafeAccessorType(TextValue)] object t, bool? value);

            // FrameExpectResult
            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            [return: UnsafeAccessorType(Result)]
            public static extern object NewResult();
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Matches")] public static extern bool Matches([UnsafeAccessorType(Result)] object r);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Received")] public static extern object? Received([UnsafeAccessorType(Result)] object r);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Log")] public static extern string[]? Log([UnsafeAccessorType(Result)] object r);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_ErrorMessage")] public static extern string? ErrorMessage([UnsafeAccessorType(Result)] object r);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_Matches")] public static extern void SetMatches([UnsafeAccessorType(Result)] object r, bool value);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_Received")] public static extern void SetReceived([UnsafeAccessorType(Result)] object r, object? value);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_Log")] public static extern void SetLog([UnsafeAccessorType(Result)] object r, string[]? value);
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_ErrorMessage")] public static extern void SetErrorMessage([UnsafeAccessorType(Result)] object r, string? value);

            // Static helpers: the first parameter only names the type that holds the member.
            [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "SerializedArgument")]
            public static extern object? SerializedArgument([UnsafeAccessorType(ScriptsHelper)] object? holder, object? arg);

            [UnsafeAccessor(UnsafeAccessorKind.StaticField, Name = "_defaultTimeout")]
            private static extern ref float DefaultTimeoutField([UnsafeAccessorType(AssertionsBase)] object? holder);
            public static float DefaultTimeout(object? holder) => DefaultTimeoutField(holder);

            [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "ConstructURLBasedOnBaseURL")]
            public static extern string ConstructUrl([UnsafeAccessorType(UrlMatch)] object? holder, string? baseUrl, string url);

            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_BaseURL")]
            public static extern string? BaseUrl([UnsafeAccessorType(ContextType)] object context);
        }
    }
}
