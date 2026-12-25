using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Catchy.Sdk
{
    public static class PwPageChecks
    {
        // Title

        // Title and URL: Playwright's Expect on the main frame, which waits in the browser (see PwExpect).

        // Compared exactly (whitespace kept), ignoring case when the comparison does.
        public static CheckOperation HasTitle(IPage page, string expected, bool not,
            Func<StringComparison> cmp, Func<float?> timeoutMs, bool isSkipped)
            => OnPage(page, "to.have.title", not, timeoutMs, isSkipped, "Page title expected to be", expected,
                () => [new() { Text = expected, IgnoreCase = PwLocatorChecks.IsIgnoreCase(cmp()) }]);

        public static CheckOperation HasTitle(IPage page, Regex pattern, bool not,
            Func<float?> timeoutMs, bool isSkipped)
            => OnPage(page, "to.have.title", not, timeoutMs, isSkipped, "Page title expected to be", pattern,
                () => [new() { Pattern = pattern, NormalizeWhiteSpace = true }]);

        // URL

        // A relative URL is resolved against the context's base URL by Playwright's Expect.
        public static CheckOperation HasUrl(IPage page, string expected, bool not,
            Func<StringComparison> cmp, Func<float?> timeoutMs, bool isSkipped)
            => OnPage(page, "to.have.url", not, timeoutMs, isSkipped, "Page URL expected to be", expected,
                () => [new() { Text = expected, IgnoreCase = PwLocatorChecks.IsIgnoreCase(cmp()) }]);

        public static CheckOperation HasUrl(IPage page, Regex pattern, bool not,
            Func<float?> timeoutMs, bool isSkipped)
            => OnPage(page, "to.have.url", not, timeoutMs, isSkipped, "Page URL expected to be", pattern,
                () => [new() { Pattern = pattern }]);

        private static CheckOperation OnPage(IPage page, string expression, bool not, Func<float?> timeoutMs, bool isSkipped,
            string message, object expected, Func<IReadOnlyList<PwExpectedText>> text)
        {
            PwExpectResult? result = null;
            return CheckOperation.Async(async () =>
            {
                result = await PwExpect.OnFrameAsync(page.MainFrame, expression, new PwExpectOptions
                {
                    IsNot = not,
                    TimeoutMs = timeoutMs(),
                    ExpectedText = text(),
                }).ConfigureAwait(false);
                return result.Passed;
            }, () => PwExpect.FailureMessage(message, not, expected, result), isSkipped);
        }

        // Aria snapshot of the whole page

        public static CheckOperation MatchesAriaSnapshot(IPage page, string template, bool not,
            Func<float?> timeoutMs, bool isSkipped)
            => PwLocatorChecks.MatchesAriaSnapshot(page.Locator("html"), template, not, timeoutMs, isSkipped);

        // Viewport

        public static CheckOperation HasViewportSize(IPage page, int width, int height,
            bool not, bool isSkipped)
            => CheckOperation.Sync(
                () => { var vp = page.ViewportSize; bool ok = vp is not null && vp.Width == width && vp.Height == height; return not ? !ok : ok; },
                () => not ? $"Expected viewport not to be {width}×{height}"
                          : $"Expected viewport {width}×{height}, but was {page.ViewportSize?.Width}×{page.ViewportSize?.Height}",
                isSkipped);

        // Storage, cookies, frames, meta tags and JSON paths: read from the test side, polled until they hold (see PwBrowser.Poll).

        // localStorage

        public static CheckOperation HasLocalStorageKey(IPage page, string key,
            bool not, Func<float?> timeoutMs, bool isSkipped)
            => PwBrowser.Poll(() => StorageItemAsync(page, "localStorage", key), val => val is not null, not, timeoutMs,
                _ => not ? $"Expected localStorage not to have key \"{key}\""
                         : $"Expected localStorage to have key \"{key}\"",
                isSkipped);

        public static CheckOperation HasLocalStorageValue(IPage page, string key, string expectedValue,
            bool not, Func<StringComparison> cmp, Func<float?> timeoutMs, bool isSkipped)
            => PwBrowser.Poll(() => StorageItemAsync(page, "localStorage", key), actual => string.Equals(actual, expectedValue, cmp()), not, timeoutMs,
                actual => not ? $"Expected localStorage[\"{key}\"] not to equal \"{expectedValue}\", but was \"{actual}\""
                              : $"Expected localStorage[\"{key}\"] = \"{expectedValue}\", but was \"{actual ?? "null"}\"",
                isSkipped);

        public static CheckOperation LocalStorageIsEmpty(IPage page, bool not,
            Func<float?> timeoutMs, bool isSkipped)
            => PwBrowser.Poll(() => page.EvaluateAsync<int>("() => window.localStorage.length"), count => count == 0, not, timeoutMs,
                count => not ? "Expected localStorage not to be empty"
                             : $"Expected localStorage to be empty, but had {count} key(s)",
                isSkipped);

        // sessionStorage

        /// <summary>Checks that a key exists in sessionStorage (value may be anything).</summary>
        public static CheckOperation HasSessionStorageKey(IPage page, string key,
            bool not, Func<float?> timeoutMs, bool isSkipped)
            => PwBrowser.Poll(() => StorageItemAsync(page, "sessionStorage", key), val => val is not null, not, timeoutMs,
                _ => not ? $"Expected sessionStorage not to have key \"{key}\""
                         : $"Expected sessionStorage to have key \"{key}\"",
                isSkipped);

        public static CheckOperation HasSessionStorageValue(IPage page, string key, string expectedValue,
            bool not, Func<StringComparison> cmp, Func<float?> timeoutMs, bool isSkipped)
            => PwBrowser.Poll(() => StorageItemAsync(page, "sessionStorage", key), actual => string.Equals(actual, expectedValue, cmp()), not, timeoutMs,
                actual => not ? $"Expected sessionStorage[\"{key}\"] not to equal \"{expectedValue}\", but was \"{actual}\""
                              : $"Expected sessionStorage[\"{key}\"] = \"{expectedValue}\", but was \"{actual ?? "null"}\"",
                isSkipped);

        private static Task<string?> StorageItemAsync(IPage page, string storage, string key)
            => page.EvaluateAsync<string?>($"k => window.{storage}.getItem(k)", key);

        // Cookies

        public static CheckOperation HasCookie(IPage page, string name, string? domain,
            bool not, Func<StringComparison> cmp, Func<float?> timeoutMs, bool isSkipped)
            => PwBrowserContextChecks.HasCookie(page.Context, name, domain, not, cmp, timeoutMs, isSkipped,
                not ? $"Expected page not to have cookie \"{name}\"" : $"Expected page to have cookie \"{name}\"");

        /// <summary>Checks that a cookie exists <em>and</em> its value matches.</summary>
        public static CheckOperation HasCookieValue(IPage page, string name, string expectedValue,
            bool not, Func<StringComparison> cmp, Func<float?> timeoutMs, bool isSkipped)
            => PwBrowserContextChecks.HasCookieValue(page.Context, name, expectedValue, not, cmp, timeoutMs, isSkipped);

        // Frames

        public static CheckOperation HasFrame(IPage page, string name,
            bool not, Func<float?> timeoutMs, bool isSkipped)
            => PwBrowser.Poll(() => Task.FromResult(page.Frame(name) is not null), found => found, not, timeoutMs,
                _ => not ? $"Expected page not to have frame \"{name}\""
                         : $"Expected page to have frame \"{name}\"",
                isSkipped);

        // Meta tag

        public static CheckOperation HasMetaTag(IPage page, string name, string content,
            bool not, Func<StringComparison> cmp, Func<float?> timeoutMs, bool isSkipped)
            => PwBrowser.Poll(
                () => page.EvaluateAsync<string?>(
                    "n => { const el = document.querySelector(`meta[name='${n}']`); return el ? el.getAttribute('content') : null; }", name),
                actual => string.Equals(actual, content, cmp()), not, timeoutMs,
                actual => not ? $"Expected meta[\"{name}\"] content not to be \"{content}\", but was \"{actual}\""
                              : $"Expected meta[\"{name}\"] content = \"{content}\", but was \"{actual ?? "not found"}\"",
                isSkipped);

        // JSON path presence

        /// <summary>
        /// Checks that a dot-separated JSON path exists in the page-level JS object
        /// returned by <paramref name="jsExpression"/> (defaults to the full response body
        /// if the page exposes it, but more commonly used after an <c>EvaluateAsync</c> call).
        /// For API response JSON path checks use <see cref="PwApiResponseChecks"/>.
        /// </summary>
        public static CheckOperation HasJsonPath(IPage page, string jsExpression, string path,
            bool not, Func<float?> timeoutMs, bool isSkipped)
            => PwBrowser.Poll(
                async () =>
                {
                    var json = await page.EvaluateAsync<string?>($"() => JSON.stringify({jsExpression})").ConfigureAwait(false);
                    using var doc = JsonDocument.Parse(json ?? "null");
                    return TryGetPath(doc.RootElement, path, out _);
                },
                found => found, not, timeoutMs,
                _ => not ? $"Expected JSON path \"{path}\" not to exist"
                         : $"Expected JSON path \"{path}\" to exist",
                isSkipped);

        public static bool TryGetPath(JsonElement root, string path, out JsonElement result)
        {
            result = root;
            foreach (var seg in path.Split('.'))
                if (result.ValueKind != JsonValueKind.Object || !result.TryGetProperty(seg, out result))
                    return false;
            return true;
        }
    }
}
