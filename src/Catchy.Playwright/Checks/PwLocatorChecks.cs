using System.Text.RegularExpressions;
using Microsoft.Playwright;
using PW = Microsoft.Playwright.Assertions;

namespace Catchy.Sdk
{
    public static class PwLocatorChecks
    {
        // Checks Playwright's Expect evaluates: in the browser, which waits and resolves the locator again on every attempt
        // (see PwExpect). Each passes the expression and its arguments as Playwright's own LocatorAssertions does, and the
        // failure keeps Playwright's wording and call log.
        private static CheckOperation Expect(ILocator loc, string expression, bool not, Func<float?> timeoutMsGetter, bool isSkipped,
            string message, object? expected = null, Func<IReadOnlyList<PwExpectedText>>? text = null, Func<float?>? number = null,
            object? value = null, object? arg = null, Func<bool?>? useInnerText = null)
        {
            PwExpectResult? result = null;
            return CheckOperation.Async(async () =>
            {
                result = await PwExpect.OnLocatorAsync(loc, expression, new PwExpectOptions
                {
                    IsNot = not,
                    TimeoutMs = timeoutMsGetter(),
                    ExpectedText = text?.Invoke(),
                    ExpectedNumber = number?.Invoke(),
                    ExpectedValue = value,
                    ExpressionArg = arg,
                    UseInnerText = useInnerText?.Invoke() ?? false,
                }).ConfigureAwait(false);
                return result.Passed;
            }, () => PwExpect.FailureMessage(message, not, expected, result), isSkipped);
        }

        private static IReadOnlyList<PwExpectedText> One(string? s = null, Regex? pattern = null, bool substring = false,
            bool normalize = false, bool? ignoreCase = null)
            => [new() { Text = s, Pattern = pattern, MatchSubstring = substring, NormalizeWhiteSpace = normalize, IgnoreCase = ignoreCase }];

        // As Expect, for checks with a message of their own, built from the value the browser had.
        private static CheckOperation Wait(ILocator loc, string expression, bool not, Func<float?> timeoutMsGetter, bool isSkipped,
            Func<string, string> describe, Func<IReadOnlyList<PwExpectedText>>? text = null, float? number = null,
            object? value = null, object? arg = null, bool useInnerText = false)
        {
            PwExpectResult? result = null;
            return CheckOperation.Async(async () =>
            {
                result = await PwExpect.OnLocatorAsync(loc, expression, new PwExpectOptions
                {
                    IsNot = not,
                    TimeoutMs = timeoutMsGetter(),
                    ExpectedText = text?.Invoke(),
                    ExpectedNumber = number,
                    ExpectedValue = value,
                    ExpressionArg = arg,
                    UseInnerText = useInnerText,
                }).ConfigureAwait(false);
                return result.Passed;
            }, () => describe(PwExpect.Format(result?.Received)), isSkipped);
        }

        // Text compared as it is (no whitespace normalization), ignoring case when the comparison does.
        private static Func<IReadOnlyList<PwExpectedText>> Raw(string expected, Func<StringComparison> cmp, bool substring = false)
            => () => One(expected, substring: substring, ignoreCase: IsIgnoreCase(cmp()));

        // State
        public static CheckOperation IsVisible(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.be.visible", not, timeoutMsGetter, isSkipped, "Locator expected to be visible");

        public static CheckOperation IsHidden(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.be.hidden", not, timeoutMsGetter, isSkipped, "Locator expected to be hidden");

        public static CheckOperation IsAttached(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.be.attached", not, timeoutMsGetter, isSkipped, "Locator expected to be attached");

        public static CheckOperation IsChecked(ILocator loc, bool not, bool? checkedValue, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.be.checked", not, timeoutMsGetter, isSkipped,
                $"Locator expected {(checkedValue == false ? "not " : "")}to be checked",
                value: checkedValue is { } c ? new Dictionary<string, object> { ["checked"] = c } : new Dictionary<string, object>());

        public static CheckOperation IsDisabled(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.be.disabled", not, timeoutMsGetter, isSkipped, "Locator expected to be disabled");

        public static CheckOperation IsEnabled(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.be.enabled", not, timeoutMsGetter, isSkipped, "Locator expected to be enabled");

        public static CheckOperation IsEditable(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.be.editable", not, timeoutMsGetter, isSkipped, "Locator expected to be editable");

        public static CheckOperation IsEmpty(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.be.empty", not, timeoutMsGetter, isSkipped, "Locator expected to be empty");

        public static CheckOperation IsFocused(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.be.focused", not, timeoutMsGetter, isSkipped, "Locator expected to be focused");

        // The ratio is read when the check runs, so a WithViewportRatio after it in the chain applies.
        public static CheckOperation IsInViewport(ILocator loc, bool not, Func<float?> timeoutMsGetter, Func<float?> ratioGetter, bool isSkipped)
            => Expect(loc, "to.be.in.viewport", not, timeoutMsGetter, isSkipped, "Locator expected to be in viewport", number: ratioGetter);

        // Text (UseInnerText and the comparison are read when the check runs)
        public static CheckOperation HasText(ILocator loc, string expected, bool not,
            Func<StringComparison> cmp, Func<float?> timeoutMsGetter, Func<bool?> useInnerTextGetter, bool isSkipped)
            => Expect(loc, "to.have.text", not, timeoutMsGetter, isSkipped, "Locator expected to have text", expected,
                text: () => One(expected, normalize: true, ignoreCase: IsIgnoreCase(cmp())), useInnerText: useInnerTextGetter);

        public static CheckOperation HasText(ILocator loc, Regex pattern, bool not,
            Func<float?> timeoutMsGetter, Func<bool?> useInnerTextGetter, bool isSkipped)
            => Expect(loc, "to.have.text", not, timeoutMsGetter, isSkipped, "Locator expected to have text matching regex", pattern,
                text: () => One(pattern: pattern, normalize: true, ignoreCase: false), useInnerText: useInnerTextGetter);

        public static CheckOperation HasText(ILocator loc, IEnumerable<string> expected, bool not,
            Func<StringComparison> cmp, Func<float?> timeoutMsGetter, Func<bool?> useInnerTextGetter, bool isSkipped)
        {
            var texts = expected.ToList();
            return Expect(loc, "to.have.text.array", not, timeoutMsGetter, isSkipped, "Locator expected to have text", texts,
                text: () => texts.Select(t => new PwExpectedText { Text = t, NormalizeWhiteSpace = true, IgnoreCase = IsIgnoreCase(cmp()) }).ToList(),
                useInnerText: useInnerTextGetter);
        }

        public static CheckOperation ContainsText(ILocator loc, string expected, bool not,
            Func<StringComparison> cmp, Func<float?> timeoutMsGetter, Func<bool?> useInnerTextGetter, bool isSkipped)
            => Expect(loc, "to.have.text", not, timeoutMsGetter, isSkipped, "Locator expected to contain text", expected,
                text: () => One(expected, substring: true, normalize: true, ignoreCase: IsIgnoreCase(cmp())), useInnerText: useInnerTextGetter);

        public static CheckOperation ContainsText(ILocator loc, Regex pattern, bool not,
            Func<float?> timeoutMsGetter, Func<bool?> useInnerTextGetter, bool isSkipped)
            => Expect(loc, "to.have.text", not, timeoutMsGetter, isSkipped, "Locator expected text matching regex", pattern,
                text: () => One(pattern: pattern, substring: true, normalize: true, ignoreCase: false), useInnerText: useInnerTextGetter);

        // Attributes
        public static CheckOperation HasAttribute(ILocator loc, string name, string value, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.attribute.value", not, timeoutMsGetter, isSkipped, $"Locator expected to have attribute '{name}'", value,
                text: () => One(value, ignoreCase: IsIgnoreCase(cmp())), arg: name);

        public static CheckOperation HasAttribute(ILocator loc, string name, Regex pattern, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.attribute.value", not, timeoutMsGetter, isSkipped, $"Locator expected to have attribute '{name}' matching regex", pattern,
                text: () => One(pattern: pattern), arg: name);

        public static CheckOperation AttributePresent(ILocator loc, string name, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Wait(loc, "to.have.attribute", not, timeoutMsGetter, isSkipped,
                _ => not ? $"Expected attribute \"{name}\" not to be present" : $"Expected attribute \"{name}\" to be present", arg: name);

        // Class / CSS / ID
        public static CheckOperation HasClass(ILocator loc, string expected, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.class", not, timeoutMsGetter, isSkipped, "Locator expected to have class", expected, text: () => One(expected));

        public static CheckOperation HasClass(ILocator loc, Regex pattern, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.class", not, timeoutMsGetter, isSkipped, "Locator expected matching regex", pattern, text: () => One(pattern: pattern));

        public static CheckOperation ContainsClass(ILocator loc, string className, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.contain.class", not, timeoutMsGetter, isSkipped, "Locator expected to contain class names", className, text: () => One(className));

        public static CheckOperation HasCss(ILocator loc, string name, string value, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.css", not, timeoutMsGetter, isSkipped, $"Locator expected to have CSS property '{name}'", value,
                text: () => One(value), arg: name);

        public static CheckOperation HasCss(ILocator loc, string name, Regex pattern, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.css", not, timeoutMsGetter, isSkipped, $"Locator expected to have CSS property '{name}' matching regex", pattern,
                text: () => One(pattern: pattern), arg: name);

        public static CheckOperation HasId(ILocator loc, string id, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.id", not, timeoutMsGetter, isSkipped, "Locator expected to have ID", id, text: () => One(id));

        public static CheckOperation HasId(ILocator loc, Regex pattern, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.id", not, timeoutMsGetter, isSkipped, "Locator expected to have ID", pattern, text: () => One(pattern: pattern));

        // Count
        public static CheckOperation HasCount(ILocator loc, int count, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.count", not, timeoutMsGetter, isSkipped, "Locator expected to have count", count, number: () => count);

        public static CheckOperation CountGreaterThan(ILocator loc, int count, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => CountBetween(loc, count + 1, int.MaxValue, not, timeoutMsGetter, isSkipped,
                actual => not ? $"Expected locator count ≤ {count}, but was {actual}" : $"Expected locator count > {count}, but was {actual}");

        public static CheckOperation CountGreaterThanOrEqual(ILocator loc, int count, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => CountBetween(loc, count, int.MaxValue, not, timeoutMsGetter, isSkipped,
                actual => not ? $"Expected locator count < {count}, but was {actual}" : $"Expected locator count ≥ {count}, but was {actual}");

        public static CheckOperation CountLessThan(ILocator loc, int count, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => CountBetween(loc, int.MinValue, count - 1, not, timeoutMsGetter, isSkipped,
                actual => not ? $"Expected locator count ≥ {count}, but was {actual}" : $"Expected locator count < {count}, but was {actual}");

        public static CheckOperation CountInRange(ILocator loc, int min, int max, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => CountBetween(loc, min, max, not, timeoutMsGetter, isSkipped,
                actual => not ? $"Expected locator count not in [{min}, {max}], but was {actual}" : $"Expected locator count in [{min}, {max}], but was {actual}");

        private static CheckOperation CountBetween(ILocator loc, int min, int max, bool not, Func<float?> timeoutMsGetter, bool isSkipped, Func<string, string> describe)
            => InBrowser(loc, () => new("count", "between") { Min = min, Max = max }, not, timeoutMsGetter, isSkipped,
                received => describe(PwBrowser.TextOf(received) ?? "0"));

        public static CheckOperation IsUnique(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Wait(loc, "to.have.count", not, timeoutMsGetter, isSkipped,
                actual => not ? $"Expected locator not to be unique, but matched {actual}" : $"Expected locator to match exactly 1 element, but matched {actual}",
                number: 1);

        // Value / JS property
        public static CheckOperation HasValue(ILocator loc, string value, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.value", not, timeoutMsGetter, isSkipped, "Locator expected to have value", value, text: () => One(value));

        public static CheckOperation HasValue(ILocator loc, Regex pattern, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.value", not, timeoutMsGetter, isSkipped, "Locator expected to have value matching regex", pattern, text: () => One(pattern: pattern));

        public static CheckOperation HasValues(ILocator loc, IEnumerable<string> values, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
        {
            var list = values.ToList();
            return Expect(loc, "to.have.values", not, timeoutMsGetter, isSkipped, "Locator expected to have values", list,
                text: () => list.Select(v => new PwExpectedText { Text = v }).ToList());
        }

        public static CheckOperation HasJsProperty(ILocator loc, string name, object value, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.property", not, timeoutMsGetter, isSkipped, $"Locator expected to have JavaScript property '{name}'", value,
                value: value, arg: name);

        // ARIA / Accessibility
        public static CheckOperation HasAccessibleName(ILocator loc, string expected, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.accessible.name", not, timeoutMsGetter, isSkipped, "Locator expected to have accessible name", expected,
                text: () => One(expected, normalize: true, ignoreCase: IsIgnoreCase(cmp())));

        public static CheckOperation HasAccessibleName(ILocator loc, Regex pattern, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.accessible.name", not, timeoutMsGetter, isSkipped, "Locator expected to have accessible name matching regex", pattern,
                text: () => One(pattern: pattern, normalize: true));

        public static CheckOperation HasAccessibleDescription(ILocator loc, string expected, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.accessible.description", not, timeoutMsGetter, isSkipped, "Locator expected to have accessible description", expected,
                text: () => One(expected, normalize: true, ignoreCase: IsIgnoreCase(cmp())));

        public static CheckOperation HasAccessibleDescription(ILocator loc, Regex pattern, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.accessible.description", not, timeoutMsGetter, isSkipped, "Locator expected to have accessible description matching regex", pattern,
                text: () => One(pattern: pattern, normalize: true));

        public static CheckOperation HasAccessibleErrorMessage(ILocator loc, string message, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.accessible.error.message", not, timeoutMsGetter, isSkipped, "Locator expected to have accessible error message", message,
                text: () => One(message));

        public static CheckOperation HasRole(ILocator loc, AriaRole role, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.have.role", not, timeoutMsGetter, isSkipped, "Locator expected to have role", role,
                text: () => One(role.ToString().ToLowerInvariant()));

        public static CheckOperation MatchesAriaSnapshot(ILocator loc, string template, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Expect(loc, "to.match.aria", not, timeoutMsGetter, isSkipped, "Locator expected to match Aria snapshot", template, value: template);

        // Custom polling checks
        public static CheckOperation InnerTextIs(ILocator loc, string expected, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped, AssertionPipeline pipeline)
            => Wait(loc, "to.have.text", not, timeoutMsGetter, isSkipped,
                actual => not ? $"Expected inner text not to equal \"{expected}\", but was \"{actual}\"" : $"Expected inner text \"{expected}\", but was \"{actual}\"",
                text: Raw(expected, cmp), useInnerText: true);

        public static CheckOperation InnerTextContains(ILocator loc, string substring, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped, AssertionPipeline pipeline)
            => Wait(loc, "to.have.text", not, timeoutMsGetter, isSkipped,
                actual => not ? $"Expected inner text not to contain \"{substring}\", but was \"{actual}\"" : $"Expected inner text to contain \"{substring}\", but was \"{actual}\"",
                text: Raw(substring, cmp, substring: true), useInnerText: true);

        public static CheckOperation InnerTextMatches(ILocator loc, Regex pattern, bool not, Func<float?> timeoutMsGetter, bool isSkipped, AssertionPipeline pipeline)
            => Wait(loc, "to.have.text", not, timeoutMsGetter, isSkipped,
                actual => not ? $"Expected inner text not to match /{pattern}/, but was \"{actual}\"" : $"Expected inner text to match /{pattern}/, but was \"{actual}\"",
                text: () => One(pattern: pattern), useInnerText: true);

        public static CheckOperation InputValueIs(ILocator loc, string expected, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped, AssertionPipeline pipeline)
            => Wait(loc, "to.have.value", not, timeoutMsGetter, isSkipped,
                actual => not ? $"Expected input value not to equal \"{expected}\", but was \"{actual}\"" : $"Expected input value \"{expected}\", but was \"{actual}\"",
                text: Raw(expected, cmp));

        public static CheckOperation InputValueContains(ILocator loc, string substring, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped, AssertionPipeline pipeline)
            => Wait(loc, "to.have.value", not, timeoutMsGetter, isSkipped,
                actual => not ? $"Expected input value not to contain \"{substring}\", but was \"{actual}\"" : $"Expected input value to contain \"{substring}\", but was \"{actual}\"",
                text: Raw(substring, cmp, substring: true));

        public static CheckOperation InputValueMatches(ILocator loc, Regex pattern, bool not, Func<float?> timeoutMsGetter, bool isSkipped, AssertionPipeline pipeline)
            => Wait(loc, "to.have.value", not, timeoutMsGetter, isSkipped,
                actual => not ? $"Expected input value not to match /{pattern}/, but was \"{actual}\"" : $"Expected input value to match /{pattern}/, but was \"{actual}\"",
                text: () => One(pattern: pattern));

        public static CheckOperation TextContentIs(ILocator loc, string expected, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped, AssertionPipeline pipeline)
            => Wait(loc, "to.have.text", not, timeoutMsGetter, isSkipped,
                actual => not ? $"Expected text content not to equal \"{expected}\", but was \"{actual}\"" : $"Expected text content \"{expected}\", but was \"{actual}\"",
                text: Raw(expected, cmp));

        public static CheckOperation TextContentContains(ILocator loc, string substring, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped, AssertionPipeline pipeline)
            => Wait(loc, "to.have.text", not, timeoutMsGetter, isSkipped,
                actual => not ? $"Expected text content not to contain \"{substring}\", but was \"{actual}\"" : $"Expected text content to contain \"{substring}\", but was \"{actual}\"",
                text: Raw(substring, cmp, substring: true));

        // Checks Expect has no expression for: Catchy's own script in the browser (see PwBrowser.CheckElementsAsync).
        public static CheckOperation InnerHtmlContains(ILocator loc, string substring, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped)
            => InBrowser(loc, () => new("html", "contains") { Text = substring, IgnoreCase = IsIgnoreCase(cmp()) }, not, timeoutMsGetter, isSkipped,
                _ => not ? $"Expected inner HTML not to contain \"{substring}\"" : $"Expected inner HTML to contain \"{substring}\"");

        // Layout / BoundingBox
        public static CheckOperation HasBoundingBox(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => InBrowser(loc, () => new("box", "present"), not, timeoutMsGetter, isSkipped,
                _ => not ? "Expected element not to have a bounding box" : "Expected element to have a bounding box (be rendered)");

        public static CheckOperation HasWidth(ILocator loc, float expected, float tolerance, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => InBrowser(loc, () => new("box", "near") { Field = "width", Number = expected, Tolerance = tolerance }, not, timeoutMsGetter, isSkipped,
                box => not ? $"Expected element width not to be {expected}±{tolerance}, but was {Side(box, "width")}" : $"Expected element width {expected}±{tolerance}, but was {Side(box, "width")}");

        public static CheckOperation HasHeight(ILocator loc, float expected, float tolerance, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => InBrowser(loc, () => new("box", "near") { Field = "height", Number = expected, Tolerance = tolerance }, not, timeoutMsGetter, isSkipped,
                box => not ? $"Expected element height not to be {expected}±{tolerance}, but was {Side(box, "height")}" : $"Expected element height {expected}±{tolerance}, but was {Side(box, "height")}");

        // Scroll
        public static CheckOperation IsScrolledToTop(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Wait(loc, "to.have.property", not, timeoutMsGetter, isSkipped,
                actual => not ? "Expected element not to be scrolled to top" : $"Expected element to be scrolled to top, but scrollTop was {actual}",
                value: 0, arg: "scrollTop");

        public static CheckOperation IsScrolledToBottom(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => InBrowser(loc, () => new("scrolledToBottom", "truthy"), not, timeoutMsGetter, isSkipped,
                _ => not ? "Expected element not to be scrolled to bottom" : "Expected element to be scrolled to bottom");

        // Eval / Computed Style
        public static CheckOperation EvalIsTruthy(ILocator loc, string expression, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => InBrowser(loc, () => new("custom", "truthy") { Custom = expression }, not, timeoutMsGetter, isSkipped,
                _ => not ? $"Expected eval({expression}) not to be truthy" : $"Expected eval({expression}) to be truthy");

        public static CheckOperation EvalIs(ILocator loc, string expression, string expected, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped)
            => InBrowser(loc, () => new("custom", "equals") { Custom = expression, Text = expected, IgnoreCase = IsIgnoreCase(cmp()) }, not, timeoutMsGetter, isSkipped,
                actual => not ? $"Expected eval({expression}) not to equal \"{expected}\", but was \"{PwBrowser.TextOf(actual)}\"" : $"Expected eval({expression}) = \"{expected}\", but was \"{PwBrowser.TextOf(actual) ?? "null"}\"");

        public static CheckOperation HasComputedStyle(ILocator loc, string property, string value, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped)
            => InBrowser(loc, () => new("style", "equals") { Name = property, Text = value, IgnoreCase = IsIgnoreCase(cmp()) }, not, timeoutMsGetter, isSkipped,
                actual => not ? $"Expected computed style '{property}' not to be \"{value}\", but was \"{PwBrowser.TextOf(actual)}\"" : $"Expected computed style '{property}' = \"{value}\", but was \"{PwBrowser.TextOf(actual) ?? "null"}\"");

        public static CheckOperation HasOpacity(ILocator loc, double expected, double tolerance, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => InBrowser(loc, () => new("style", "near") { Name = "opacity", Number = expected, Tolerance = tolerance }, not, timeoutMsGetter, isSkipped,
                raw => not ? $"Expected opacity not to be {expected}±{tolerance}, but was \"{PwBrowser.TextOf(raw)}\"" : $"Expected opacity {expected}±{tolerance}, but was \"{PwBrowser.TextOf(raw) ?? "null"}\"");

        // Form elements
        public static CheckOperation HasSelectedOption(ILocator loc, string textOrValue, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped)
            => InBrowser(loc, () => new("selected", "selected") { Text = textOrValue, IgnoreCase = IsIgnoreCase(cmp()) }, not, timeoutMsGetter, isSkipped,
                selected => not ? $"Expected selected option not to be \"{textOrValue}\""
                    : $"Expected selected option \"{textOrValue}\", but text was \"{Field(selected, "text")}\" / value was \"{Field(selected, "value")}\"");

        public static CheckOperation IsRequired(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Wait(loc, "to.have.attribute", not, timeoutMsGetter, isSkipped,
                _ => not ? "Expected element not to be required" : "Expected element to be required", arg: "required");

        public static CheckOperation IsReadonly(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Wait(loc, "to.have.attribute", not, timeoutMsGetter, isSkipped,
                _ => not ? "Expected element not to be readonly" : "Expected element to be readonly", arg: "readonly");

        public static CheckOperation HasMaxLength(ILocator loc, int length, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Wait(loc, "to.have.attribute.value", not, timeoutMsGetter, isSkipped,
                val => not ? $"Expected maxlength not to be {length}, but was \"{val}\"" : $"Expected maxlength = {length}, but was \"{val}\"",
                text: () => One(length.ToString(System.Globalization.CultureInfo.InvariantCulture)), arg: "maxlength");

        public static CheckOperation HasTabIndex(ILocator loc, int index, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Wait(loc, "to.have.attribute.value", not, timeoutMsGetter, isSkipped,
                val => not ? $"Expected tabindex not to be {index}, but was \"{val}\"" : $"Expected tabindex = {index}, but was \"{val}\"",
                text: () => One(index.ToString(System.Globalization.CultureInfo.InvariantCulture)), arg: "tabindex");

        // A check of Catchy's script: the message is built from the value the script read last; an error (strict mode, a
        // failing expression) follows it.
        private static CheckOperation InBrowser(ILocator loc, Func<PwBrowser.ElementCheck> check, bool not, Func<float?> timeoutMsGetter, bool isSkipped,
            Func<System.Text.Json.JsonElement, string> describe)
        {
            (bool Passed, PwBrowser.ElementReading Last, string? Error) result = default;
            return CheckOperation.Async(async () =>
            {
                result = await PwBrowser.CheckElementsAsync(loc, check(), not, timeoutMsGetter()).ConfigureAwait(false);
                return result.Passed;
            }, () => describe(result.Last.Received) + PwBrowser.Detail(result.Error), isSkipped);
        }

        // A side of a bounding box for a message: the number as .NET prints it, or that there is no box.
        private static string Side(System.Text.Json.JsonElement box, string side)
            => box.ValueKind == System.Text.Json.JsonValueKind.Object ? ((float)box.GetProperty(side).GetDouble()).ToString() : "not rendered";

        private static string? Field(System.Text.Json.JsonElement value, string name)
            => value.ValueKind == System.Text.Json.JsonValueKind.Object && value.TryGetProperty(name, out var field) ? PwBrowser.TextOf(field) : null;

        // Helpers
        public static CheckOperation PwOp(bool isSkipped, Func<Task> fn, string defaultFail)
        {
            string? captured = null;
            return CheckOperation.Async(async () =>
            {
                captured = null;
                try { await fn().ConfigureAwait(false); return true; }
                catch (PlaywrightException ex) { captured = ex.Message.Trim(); return false; }
            }, () => captured ?? defaultFail, isSkipped);
        }

        public static bool IsIgnoreCase(StringComparison c) =>
            c is StringComparison.OrdinalIgnoreCase
               or StringComparison.CurrentCultureIgnoreCase
               or StringComparison.InvariantCultureIgnoreCase;
    }
}
