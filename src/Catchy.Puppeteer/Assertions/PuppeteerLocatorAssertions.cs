using System.Diagnostics;
using System.Runtime.CompilerServices;
using Catchy.Sdk;
using PuppeteerSharp;

namespace Catchy
{
    public static partial class PuppeteerAsserterExtensions
    {
        /// <summary>Starts assertions for a <see cref="PuppeteerLocator"/>: a Playwright selector on a Puppeteer page.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<PuppeteerLocator> That(this Asserter a, PuppeteerLocator value,
            [CallerArgumentExpression(nameof(a))] string? aExpr = null,
            [CallerArgumentExpression(nameof(value))] string? vExpr = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0,
            [CallerMemberName] string? member = null)
            => new(a.NewPipeline(asserterExpr: aExpr, methodName: "That", valueExpr: vExpr, file: file, line: line, member: member), value);
    }

    public static partial class PuppeteerPageAssertionsExtensions
    {
        /// <summary>
        /// The elements for a Playwright <paramref name="selector"/> (<c>role=button[name="Save"]</c>, <c>text=Saved</c>, CSS,
        /// <c>&gt;&gt;</c> chaining, <c>nth=</c>), resolved again in the browser on every attempt of the checks after it:
        /// <c>.Locator("role=button[name=\"Pay\"]").IsEnabled()</c>.
        /// </summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<PuppeteerLocator> Locator(this ValueAssertions<IPage> a, string selector,
            [CallerArgumentExpression(nameof(selector))] string? expr = null)
        {
            a.Link("Locator", expr);
            return new ValueAssertions<PuppeteerLocator>(a.GetPipeline(), () => Task.FromResult<PuppeteerLocator?>(new PuppeteerLocator(a.GetValue(), selector)));
        }
    }

    /// <summary>
    /// Checks of a <see cref="PuppeteerLocator"/> with Playwright's semantics: its rules for visible, enabled and checked, its
    /// text normalization (white space collapsed, <c>textContent</c>), and its strict mode (one element for a single-element check).
    /// </summary>
    public static class PuppeteerLocatorAssertionsExtensions
    {
        /// <summary>Sets how long the checks after it wait (<see cref="AssertionSettings.DefaultPollingTimeout"/> by default).</summary>
        public static ValueAssertions<PuppeteerLocator> WithTimeout(this ValueAssertions<PuppeteerLocator> a, TimeSpan timeout,
            [CallerArgumentExpression(nameof(timeout))] string? expr = null)
        {
            a.GetPipeline().Slots.Set(PollingSlots.Timeout, timeout);
            a.Link("WithTimeout", expr);
            return a;
        }

        /// <summary>Asserts that the element is visible, as Playwright decides it.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<PuppeteerLocator> IsVisible(this ValueAssertions<PuppeteerLocator> a)
            => a.State("IsVisible", "to.be.visible", "to be visible");

        /// <summary>Asserts that the element is hidden or that no element matches.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<PuppeteerLocator> IsHidden(this ValueAssertions<PuppeteerLocator> a)
            => a.State("IsHidden", "to.be.hidden", "to be hidden");

        /// <summary>Asserts that the element is enabled.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<PuppeteerLocator> IsEnabled(this ValueAssertions<PuppeteerLocator> a)
            => a.State("IsEnabled", "to.be.enabled", "to be enabled");

        /// <summary>Asserts that the element is disabled.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<PuppeteerLocator> IsDisabled(this ValueAssertions<PuppeteerLocator> a)
            => a.State("IsDisabled", "to.be.disabled", "to be disabled");

        /// <summary>Asserts that the checkbox or radio button is checked.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<PuppeteerLocator> IsChecked(this ValueAssertions<PuppeteerLocator> a)
            => a.State("IsChecked", "to.be.checked", "to be checked", () => new() { ["expectedValue"] = new Dictionary<string, object?> { ["checked"] = true } });

        /// <summary>Asserts that the checkbox or radio button is not checked.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<PuppeteerLocator> IsNotChecked(this ValueAssertions<PuppeteerLocator> a)
            => a.State("IsNotChecked", "to.be.checked", "not to be checked", () => new() { ["expectedValue"] = new Dictionary<string, object?> { ["checked"] = false } });

        /// <summary>Asserts the element's text, white space collapsed.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<PuppeteerLocator> HasText(this ValueAssertions<PuppeteerLocator> a, string expected,
            [CallerArgumentExpression(nameof(expected))] string? expr = null)
            => a.Text("HasText", expr, expected, substring: false, $"to have text \"{expected}\"", "text");

        /// <summary>Asserts that the element's text, white space collapsed, contains <paramref name="expected"/>.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<PuppeteerLocator> ContainsText(this ValueAssertions<PuppeteerLocator> a, string expected,
            [CallerArgumentExpression(nameof(expected))] string? expr = null)
            => a.Text("ContainsText", expr, expected, substring: true, $"to contain text \"{expected}\"", "text");

        /// <summary>Asserts the element's current value (an input, a textarea, a select).</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<PuppeteerLocator> HasValue(this ValueAssertions<PuppeteerLocator> a, string expected,
            [CallerArgumentExpression(nameof(expected))] string? expr = null)
        {
            a.Link("HasValue", expr);
            a.Op(x => PuppeteerLocatorChecks.OnLocator(x.GetValue, "to.have.value", false,
                () => new Dictionary<string, object?> { ["expectedText"] = Expected(expected, substring: false, normalize: false, PuppeteerChecks.IgnoresCase(x.GetPipeline())) },
                r => Failure(x.GetValue(), $"to have value \"{expected}\"", r, "value"), x.GetPipeline(), x.IsSkipped()));
            return a;
        }

        /// <summary>Asserts that the element has the HTML attribute <paramref name="name"/>.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<PuppeteerLocator> HasAttribute(this ValueAssertions<PuppeteerLocator> a, string name,
            [CallerArgumentExpression(nameof(name))] string? expr = null)
        {
            a.Link("HasAttribute", expr);
            a.Op(x => PuppeteerLocatorChecks.OnLocator(x.GetValue, "to.have.attribute", false,
                () => new Dictionary<string, object?> { ["expressionArg"] = name },
                r => Failure(x.GetValue(), $"to have the attribute \"{name}\"", r, received: null), x.GetPipeline(), x.IsSkipped()));
            return a;
        }

        /// <summary>Asserts that the HTML attribute <paramref name="name"/> has the value <paramref name="expected"/>.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<PuppeteerLocator> HasAttribute(this ValueAssertions<PuppeteerLocator> a, string name, string expected,
            [CallerArgumentExpression(nameof(name))] string? nameExpr = null,
            [CallerArgumentExpression(nameof(expected))] string? expr = null)
        {
            a.Link("HasAttribute", nameExpr, expr);
            a.Op(x => PuppeteerLocatorChecks.OnLocator(x.GetValue, "to.have.attribute.value", false,
                () => new Dictionary<string, object?>
                {
                    ["expressionArg"] = name,
                    ["expectedText"] = Expected(expected, substring: false, normalize: false, PuppeteerChecks.IgnoresCase(x.GetPipeline())),
                },
                r => Failure(x.GetValue(), $"to have the attribute \"{name}\" \"{expected}\"", r, "attribute"), x.GetPipeline(), x.IsSkipped()));
            return a;
        }

        /// <summary>Asserts that the element has the class <paramref name="className"/> (among others).</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<PuppeteerLocator> HasClass(this ValueAssertions<PuppeteerLocator> a, string className,
            [CallerArgumentExpression(nameof(className))] string? expr = null)
        {
            a.Link("HasClass", expr);
            a.Op(x => PuppeteerLocatorChecks.OnLocator(x.GetValue, "to.contain.class", false,
                () => new Dictionary<string, object?> { ["expectedText"] = Expected(className, substring: false, normalize: false, ignoreCase: false) },
                r => Failure(x.GetValue(), $"to have the class \"{className}\"", r, "class"), x.GetPipeline(), x.IsSkipped()));
            return a;
        }

        /// <summary>Asserts how many elements the selector matches.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<PuppeteerLocator> HasCount(this ValueAssertions<PuppeteerLocator> a, int count,
            [CallerArgumentExpression(nameof(count))] string? expr = null)
        {
            a.Link("HasCount", expr);
            a.Op(x => PuppeteerLocatorChecks.OnLocator(x.GetValue, "to.have.count", false,
                () => new Dictionary<string, object?> { ["expectedNumber"] = count },
                r => $"Expected locator \"{x.GetValue()}\" to match {count} element(s), but it matched {PuppeteerLocatorChecks.TextOf(r.Received) ?? "?"}",
                x.GetPipeline(), x.IsSkipped()));
            return a;
        }

        private static ValueAssertions<PuppeteerLocator> State(this ValueAssertions<PuppeteerLocator> a, string name, string expression,
            string what, Func<Dictionary<string, object?>>? options = null)
        {
            a.Link(name);
            a.Op(x => PuppeteerLocatorChecks.OnLocator(x.GetValue, expression, false, options is null ? null : () => options(),
                r => Failure(x.GetValue(), what, r, received: null), x.GetPipeline(), x.IsSkipped()));
            return a;
        }

        private static ValueAssertions<PuppeteerLocator> Text(this ValueAssertions<PuppeteerLocator> a, string name, string? expr,
            string expected, bool substring, string what, string received)
        {
            a.Link(name, expr);
            a.Op(x => PuppeteerLocatorChecks.OnLocator(x.GetValue, "to.have.text", false,
                () => new Dictionary<string, object?> { ["expectedText"] = Expected(expected, substring, normalize: true, PuppeteerChecks.IgnoresCase(x.GetPipeline())) },
                r => Failure(x.GetValue(), what, r, received), x.GetPipeline(), x.IsSkipped()));
            return a;
        }

        // Playwright's expected text, as its expect takes it.
        private static object[] Expected(string text, bool substring, bool normalize, bool ignoreCase)
            => [new Dictionary<string, object?> { ["string"] = text, ["matchSubstring"] = substring, ["normalizeWhiteSpace"] = normalize, ["ignoreCase"] = ignoreCase }];

        private static string Failure(PuppeteerLocator locator, string what, LocatorReading reading, string? received)
        {
            var message = $"Expected locator \"{locator}\" {what}";
            if (reading.Missing) return message + ", but no element matched";
            if (received is not null && PuppeteerLocatorChecks.TextOf(reading.Received) is { } value) return $"{message}, but the {received} was \"{value}\"";
            return message;
        }
    }
}
