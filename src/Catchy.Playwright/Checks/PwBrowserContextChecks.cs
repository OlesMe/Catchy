using Microsoft.Playwright;

namespace Catchy.Sdk
{
    public static class PwBrowserContextChecks
    {
        // Cookies and pages are not in a page: read from the test side, polled until they hold (see PwBrowser.Poll).

        public static CheckOperation HasCookie(IBrowserContext ctx, string name, string? domain,
            bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped)
            => HasCookie(ctx, name, domain, not, cmp, timeoutMsGetter, isSkipped,
                not ? $"Expected context not to have cookie \"{name}\"" : $"Expected context to have cookie \"{name}\"");

        internal static CheckOperation HasCookie(IBrowserContext ctx, string name, string? domain,
            bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped, string failure)
            => PwBrowser.Poll(ctx.CookiesAsync,
                cookies =>
                {
                    var comparison = cmp();
                    return cookies.Any(c => string.Equals(c.Name, name, comparison) && (domain is null || c.Domain.Contains(domain, comparison)));
                },
                not, timeoutMsGetter, _ => failure, isSkipped);

        public static CheckOperation HasCookieValue(IBrowserContext ctx, string name, string expected,
            bool not, Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped)
            => PwBrowser.Poll(async () => (await ctx.CookiesAsync().ConfigureAwait(false)).FirstOrDefault(c => c.Name == name),
                cookie => cookie is not null && string.Equals(cookie.Value, expected, cmp()),
                not, timeoutMsGetter,
                cookie => not ? $"Expected cookie \"{name}\" not to equal \"{expected}\", but was \"{cookie?.Value}\""
                              : $"Expected cookie \"{name}\" = \"{expected}\", but was \"{cookie?.Value ?? "not found"}\"",
                isSkipped);

        public static CheckOperation HasCookies(IBrowserContext ctx, bool not,
            Func<float?> timeoutMsGetter, bool isSkipped)
            => PwBrowser.Poll(async () => (await ctx.CookiesAsync().ConfigureAwait(false)).Count, count => count > 0, not, timeoutMsGetter,
                count => not ? $"Expected no cookies, but found {count}"
                             : "Expected context to have cookies, but had none",
                isSkipped);

        public static CheckOperation PageCountIs(IBrowserContext ctx, int count, bool not,
            Func<float?> timeoutMsGetter, bool isSkipped)
            => PwBrowser.Poll(() => Task.FromResult(ctx.Pages.Count), actual => actual == count, not, timeoutMsGetter,
                actual => not ? $"Expected page count not to be {count}, but was {actual}"
                              : $"Expected page count = {count}, but was {actual}",
                isSkipped);

        public static CheckOperation HasOpenPages(IBrowserContext ctx, bool not,
            Func<float?> timeoutMsGetter, bool isSkipped)
            => PwBrowser.Poll(() => Task.FromResult(ctx.Pages.Count), actual => actual > 0, not, timeoutMsGetter,
                actual => not ? $"Expected context to have no open pages, but had {actual}"
                              : "Expected context to have open pages, but had none",
                isSkipped);
    }
}
