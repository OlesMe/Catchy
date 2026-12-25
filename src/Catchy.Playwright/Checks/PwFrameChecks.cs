using Microsoft.Playwright;

namespace Catchy.Sdk
{
    public static class PwFrameChecks
    {
        public static CheckOperation HasUrl(IFrame frame, string url, bool not,
            Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped)
            => Wait(frame, "to.have.url", not, timeoutMsGetter, isSkipped,
                () => [new() { Text = url, IgnoreCase = PwLocatorChecks.IsIgnoreCase(cmp()) }],
                () => not ? $"Expected frame URL not to be \"{url}\", but was \"{frame.Url}\""
                          : $"Expected frame URL = \"{url}\", but was \"{frame.Url}\"");

        public static CheckOperation UrlContains(IFrame frame, string substring, bool not,
            Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped)
            => Wait(frame, "to.have.url", not, timeoutMsGetter, isSkipped,
                () => [new() { Text = substring, MatchSubstring = true, IgnoreCase = PwLocatorChecks.IsIgnoreCase(cmp()) }],
                () => not ? $"Expected frame URL not to contain \"{substring}\", but was \"{frame.Url}\""
                          : $"Expected frame URL to contain \"{substring}\", but was \"{frame.Url}\"");

        public static CheckOperation HasName(IFrame frame, string name, bool not,
            Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped)
            => PwBrowser.Poll(() => Task.FromResult(frame.Name), actual => string.Equals(actual, name, cmp()), not, timeoutMsGetter,
                actual => not ? $"Expected frame name not to be \"{name}\", but was \"{actual}\""
                              : $"Expected frame name = \"{name}\", but was \"{actual}\"",
                isSkipped);

        public static CheckOperation IsDetached(IFrame frame, bool not, bool isSkipped)
            => CheckOperation.Sync(
                () => not ? !frame.IsDetached : frame.IsDetached,
                () => not ? "Expected frame not to be detached" : "Expected frame to be detached",
                isSkipped);

        // With no expected title the check is "has a title at all", which Expect has no expression for.
        public static CheckOperation HasTitle(IFrame frame, string? expected, bool not,
            Func<StringComparison> cmp, Func<float?> timeoutMsGetter, bool isSkipped)
        {
            if (expected is not null)
            {
                PwExpectResult? result = null;
                return CheckOperation.Async(async () =>
                {
                    result = await ExpectAsync(frame, "to.have.title", not, timeoutMsGetter,
                        [new() { Text = expected, IgnoreCase = PwLocatorChecks.IsIgnoreCase(cmp()) }]).ConfigureAwait(false);
                    return result.Passed;
                }, () => not ? $"Expected frame title not to be \"{expected}\", but was \"{PwExpect.Format(result?.Received)}\""
                             : $"Expected frame title = \"{expected}\", but was \"{PwExpect.Format(result?.Received)}\"", isSkipped);
            }

            return PwBrowser.Poll(frame.TitleAsync, title => title is not null, not, timeoutMsGetter,
                actual => not ? $"Expected frame to have no title, but was \"{actual}\"" : "Expected frame to have a title", isSkipped);
        }

        private static Task<PwExpectResult> ExpectAsync(IFrame frame, string expression, bool not, Func<float?> timeoutMsGetter,
            IReadOnlyList<PwExpectedText> text)
            => PwExpect.OnFrameAsync(frame, expression, new PwExpectOptions
            {
                IsNot = not,
                TimeoutMs = timeoutMsGetter(),
                ExpectedText = text,
            });

        // The browser waits for the frame's URL or title (see PwExpect).
        private static CheckOperation Wait(IFrame frame, string expression, bool not, Func<float?> timeoutMsGetter, bool isSkipped,
            Func<IReadOnlyList<PwExpectedText>> text, Func<string> failure)
            => CheckOperation.Async(async () => (await ExpectAsync(frame, expression, not, timeoutMsGetter, text()).ConfigureAwait(false)).Passed,
                failure, isSkipped);

        public static CheckOperation ChildFrameCountIs(IFrame frame, int count, bool not,
            Func<float?> timeoutMsGetter, bool isSkipped)
            => PwBrowser.Poll(() => Task.FromResult(frame.ChildFrames.Count), actual => actual == count, not, timeoutMsGetter,
                actual => not ? $"Expected child frame count not to be {count}, but was {actual}"
                              : $"Expected child frame count = {count}, but was {actual}",
                isSkipped);
    }
}
