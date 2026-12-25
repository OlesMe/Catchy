using System.Diagnostics;
using System.Runtime.CompilerServices;
using Catchy.Sdk;
using PuppeteerSharp;

namespace Catchy
{
    public static partial class PuppeteerAsserterExtensions
    {
        /// <summary>Starts assertions for a PuppeteerSharp <see cref="IPage"/>.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<IPage> That(this Asserter a, IPage value,
            [CallerArgumentExpression(nameof(a))] string? aExpr = null,
            [CallerArgumentExpression(nameof(value))] string? vExpr = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0,
            [CallerMemberName] string? member = null)
            => new(a.NewPipeline(asserterExpr: aExpr, methodName: "That", valueExpr: vExpr, file: file, line: line, member: member), value);
    }

    public static partial class PuppeteerPageAssertionsExtensions
    {
        /// <summary>Sets how long the checks after it wait (<see cref="AssertionSettings.DefaultPollingTimeout"/> by default).</summary>
        public static ValueAssertions<IPage> WithTimeout(this ValueAssertions<IPage> a, TimeSpan timeout,
            [CallerArgumentExpression(nameof(timeout))] string? expr = null)
        {
            a.GetPipeline().Slots.Set(PollingSlots.Timeout, timeout);
            a.Link("WithTimeout", expr);
            return a;
        }

        /// <summary>Asserts the page title, waiting in the browser for it to become <paramref name="expected"/>.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<IPage> HasTitle(this ValueAssertions<IPage> a, string expected,
            [CallerArgumentExpression(nameof(expected))] string? expr = null)
        {
            a.Link("HasTitle", expr);
            a.Op(x => PuppeteerChecks.OnPage(x.GetValue, "() => document.title", "eq", expected,
                PuppeteerChecks.IgnoresCase(x.GetPipeline()),
                actual => $"Expected title \"{expected}\", but was {Quote(actual)}", x.GetPipeline(), x.IsSkipped()));
            return a;
        }

        /// <summary>Asserts the page URL, waiting in the browser for it to become <paramref name="expected"/>.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<IPage> HasUrl(this ValueAssertions<IPage> a, string expected,
            [CallerArgumentExpression(nameof(expected))] string? expr = null)
        {
            a.Link("HasUrl", expr);
            a.Op(x => PuppeteerChecks.OnPage(x.GetValue, "() => location.href", "eq", expected,
                PuppeteerChecks.IgnoresCase(x.GetPipeline()),
                actual => $"Expected URL \"{expected}\", but was {Quote(actual)}", x.GetPipeline(), x.IsSkipped()));
            return a;
        }

        /// <summary>The page URL, read once when the checks run: <c>.Url().Contains("/checkout")</c>.</summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<string?> Url(this ValueAssertions<IPage> a) => a.For(p => (string?)p.Url, "Url");

        /// <summary>The page title, read once when the checks run.</summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<string?> Title(this ValueAssertions<IPage> a)
        {
            a.Link("Title");
            return new ValueAssertions<string?>(a.GetPipeline(), async () => await a.GetValue().GetTitleAsync().ConfigureAwait(false));
        }

        /// <summary>
        /// The element for <paramref name="selector"/> (Puppeteer selectors, including <c>::-p-text(...)</c> and
        /// <c>::-p-aria(...)</c>), waited for when the checks run; the chain fails when none appears:
        /// <c>.Element("#submit").IsVisible()</c>.
        /// </summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<IElementHandle> Element(this ValueAssertions<IPage> a, string selector,
            [CallerArgumentExpression(nameof(selector))] string? expr = null)
        {
            a.Link("Element", expr);
            var pipeline = a.GetPipeline();
            return new ValueAssertions<IElementHandle>(pipeline, () => PuppeteerChecks.FindAsync(a.GetValue(), selector, pipeline)!);
        }

        /// <summary>The elements for <paramref name="selector"/>, found once when the checks run: <c>.Elements("li").HasCount(3)</c>.</summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<IEnumerable<IElementHandle>?> Elements(this ValueAssertions<IPage> a, string selector,
            [CallerArgumentExpression(nameof(selector))] string? expr = null)
        {
            a.Link("Elements", expr);
            return new ValueAssertions<IEnumerable<IElementHandle>?>(a.GetPipeline(),
                async () => await a.GetValue().QuerySelectorAllAsync(selector).ConfigureAwait(false));
        }

        private static string Quote(object? value) => value is null ? "null" : $"\"{value}\"";
    }
}
