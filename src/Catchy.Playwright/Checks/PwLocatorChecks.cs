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
                    TimeoutMs = timeoutMsGetter() ?? PwExpect.DefaultTimeoutMs,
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
                    TimeoutMs = timeoutMsGetter() ?? PwExpect.DefaultTimeoutMs,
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
        {
            int actual = 0;
            return CheckOperation.Async(async () => await PwPolling.PollUntilAsync(async () => { actual = await loc.CountAsync().ConfigureAwait(false); return not ? actual <= count : actual > count; }, timeoutMsGetter ).ConfigureAwait(false),
                () => not ? $"Expected locator count ≤ {count}, but was {actual}" : $"Expected locator count > {count}, but was {actual}", isSkipped);
        }

        public static CheckOperation CountGreaterThanOrEqual(ILocator loc, int count, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
        {
            int actual = 0;
            return CheckOperation.Async(async () => await PwPolling.PollUntilAsync(async () => { actual = await loc.CountAsync().ConfigureAwait(false); return not ? actual < count : actual >= count; }, timeoutMsGetter ).ConfigureAwait(false),
                () => not ? $"Expected locator count < {count}, but was {actual}" : $"Expected locator count ≥ {count}, but was {actual}", isSkipped);
        }

        public static CheckOperation CountLessThan(ILocator loc, int count, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
        {
            int actual = 0;
            return CheckOperation.Async(async () => await PwPolling.PollUntilAsync(async () => { actual = await loc.CountAsync().ConfigureAwait(false); return not ? actual >= count : actual < count; }, timeoutMsGetter ).ConfigureAwait(false),
                () => not ? $"Expected locator count ≥ {count}, but was {actual}" : $"Expected locator count < {count}, but was {actual}", isSkipped);
        }

        public static CheckOperation CountInRange(ILocator loc, int min, int max, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
        {
            int actual = 0;
            return CheckOperation.Async(async () => await PwPolling.PollUntilAsync(async () => { actual = await loc.CountAsync().ConfigureAwait(false); bool r = actual >= min && actual <= max; return not ? !r : r; }, timeoutMsGetter ).ConfigureAwait(false),
                () => not ? $"Expected locator count not in [{min}, {max}], but was {actual}" : $"Expected locator count in [{min}, {max}], but was {actual}", isSkipped);
        }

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

        public static CheckOperation InnerHtmlContains(ILocator loc, string substring, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped, AssertionPipeline pipeline)
        {
            string? actual = null;
            return CheckOperation.Async(async () => await PwPolling.PollUntilAsync(async () => { actual = await loc.InnerHTMLAsync().ConfigureAwait(false); bool ok = actual.Contains(substring, cmp()); return not ? !ok : ok; }, timeoutMsGetter, pipeline).ConfigureAwait(false),
                () => not ? $"Expected inner HTML not to contain \"{substring}\"" : $"Expected inner HTML to contain \"{substring}\"", isSkipped);
        }

        // Layout / BoundingBox
        public static CheckOperation HasBoundingBox(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => CheckOperation.Async(async () => await PwPolling.PollUntilAsync(async () => { var box = await loc.BoundingBoxAsync().ConfigureAwait(false); return not ? box is null : box is not null; }, timeoutMsGetter).ConfigureAwait(false),
                () => not ? "Expected element not to have a bounding box" : "Expected element to have a bounding box (be rendered)", isSkipped);

        public static CheckOperation HasWidth(ILocator loc, float expected, float tolerance, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
        {
            float actual = 0;
            return CheckOperation.Async(async () => await PwPolling.PollUntilAsync(async () => { var box = await loc.BoundingBoxAsync().ConfigureAwait(false); if (box is null) return not; actual = box.Width; bool ok = Math.Abs(actual - expected) <= tolerance; return not ? !ok : ok; }, timeoutMsGetter).ConfigureAwait(false),
                () => not ? $"Expected element width not to be {expected}±{tolerance}, but was {actual}" : $"Expected element width {expected}±{tolerance}, but was {actual}", isSkipped);
        }

        public static CheckOperation HasHeight(ILocator loc, float expected, float tolerance, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
        {
            float actual = 0;
            return CheckOperation.Async(async () => await PwPolling.PollUntilAsync(async () => { var box = await loc.BoundingBoxAsync().ConfigureAwait(false); if (box is null) return not; actual = box.Height; bool ok = Math.Abs(actual - expected) <= tolerance; return not ? !ok : ok; }, timeoutMsGetter).ConfigureAwait(false),
                () => not ? $"Expected element height not to be {expected}±{tolerance}, but was {actual}" : $"Expected element height {expected}±{tolerance}, but was {actual}", isSkipped);
        }

        // Scroll
        public static CheckOperation IsScrolledToTop(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => Wait(loc, "to.have.property", not, timeoutMsGetter, isSkipped,
                actual => not ? "Expected element not to be scrolled to top" : $"Expected element to be scrolled to top, but scrollTop was {actual}",
                value: 0, arg: "scrollTop");

        public static CheckOperation IsScrolledToBottom(ILocator loc, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => CheckOperation.Async(async () => await PwPolling.PollUntilAsync(async () => { bool r = await loc.EvaluateAsync<bool>("el => el.scrollTop + el.clientHeight >= el.scrollHeight - 1").ConfigureAwait(false); return not ? !r : r; }, timeoutMsGetter).ConfigureAwait(false),
                () => not ? "Expected element not to be scrolled to bottom" : "Expected element to be scrolled to bottom", isSkipped);

        // Eval / Computed Style
        public static CheckOperation EvalIsTruthy(ILocator loc, string expression, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
            => CheckOperation.Async(async () => await PwPolling.PollUntilAsync(async () => { bool r = await loc.EvaluateAsync<bool>(expression).ConfigureAwait(false); return not ? !r : r; }, timeoutMsGetter).ConfigureAwait(false),
                () => not ? $"Expected eval({expression}) not to be truthy" : $"Expected eval({expression}) to be truthy", isSkipped);

        public static CheckOperation EvalIs(ILocator loc, string expression, string expected, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped)
        {
            string? actual = null;
            return CheckOperation.Async(async () => await PwPolling.PollUntilAsync(async () => { actual = await loc.EvaluateAsync<string>(expression).ConfigureAwait(false); bool eq = string.Equals(actual, expected, cmp()); return not ? !eq : eq; }, timeoutMsGetter).ConfigureAwait(false),
                () => not ? $"Expected eval({expression}) not to equal \"{expected}\", but was \"{actual}\"" : $"Expected eval({expression}) = \"{expected}\", but was \"{actual ?? "null"}\"", isSkipped);
        }

        public static CheckOperation HasComputedStyle(ILocator loc, string property, string value, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped)
        {
            string? actual = null;
            return CheckOperation.Async(async () => await PwPolling.PollUntilAsync(async () => { actual = await loc.EvaluateAsync<string>($"el => getComputedStyle(el)['{property}']").ConfigureAwait(false); bool eq = string.Equals(actual, value, cmp()); return not ? !eq : eq; }, timeoutMsGetter).ConfigureAwait(false),
                () => not ? $"Expected computed style '{property}' not to be \"{value}\", but was \"{actual}\"" : $"Expected computed style '{property}' = \"{value}\", but was \"{actual ?? "null"}\"", isSkipped);
        }

        public static CheckOperation HasOpacity(ILocator loc, double expected, double tolerance, bool not, Func<float?> timeoutMsGetter, bool isSkipped)
        {
            string? raw = null; double actual = 0;
            return CheckOperation.Async(async () => await PwPolling.PollUntilAsync(async () =>
            {
                raw = await loc.EvaluateAsync<string>("el => getComputedStyle(el).opacity").ConfigureAwait(false);
                bool parsed = double.TryParse(raw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out actual);
                bool ok = parsed && Math.Abs(actual - expected) <= tolerance;
                return not ? !ok : ok;
            }, timeoutMsGetter).ConfigureAwait(false),
                () => not ? $"Expected opacity not to be {expected}±{tolerance}, but was \"{raw}\"" : $"Expected opacity {expected}±{tolerance}, but was \"{raw ?? "null"}\"", isSkipped);
        }

        // Form elements
        public static CheckOperation HasSelectedOption(ILocator loc, string textOrValue, bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped)
        {
            string? selectedText = null; string? selectedValue = null;
            return CheckOperation.Async(async () => await PwPolling.PollUntilAsync(async () =>
            {
                selectedText = await loc.EvaluateAsync<string>("el => el.options[el.selectedIndex]?.text ?? ''").ConfigureAwait(false);
                selectedValue = await loc.EvaluateAsync<string>("el => el.value").ConfigureAwait(false);
                var c = cmp();
                bool ok = string.Equals(selectedText, textOrValue, c) || string.Equals(selectedValue, textOrValue, c);
                return not ? !ok : ok;
            }, timeoutMsGetter).ConfigureAwait(false),
                () => not ? $"Expected selected option not to be \"{textOrValue}\"" : $"Expected selected option \"{textOrValue}\", but text was \"{selectedText}\" / value was \"{selectedValue}\"", isSkipped);
        }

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
