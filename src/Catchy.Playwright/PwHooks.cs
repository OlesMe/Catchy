using Microsoft.Playwright;

namespace Catchy
{
    /// <summary>
    /// Ready hooks for <see cref="AssertionSettings.OnAssertion"/>, which reports each chain's outcome once, hard or soft,
    /// polled or not: <c>Asserter.NewStateful(s =&gt; s.OnAssertion = [PwHooks.ScreenshotOnFailure(page, "screenshots")])</c>.
    /// </summary>
    public static class PwHooks
    {
        /// <summary>
        /// Saves a screenshot of <paramref name="page"/> into <paramref name="directory"/> when an assertion fails, named
        /// after the test method and the time (<c>Checkout_shows_total-20261226-142501-123.png</c>).
        /// </summary>
        public static Func<AssertionInfo, ValueTask> ScreenshotOnFailure(IPage page, string directory)
            => async info =>
            {
                if (info.Status != AssertionStatus.Failed) return;
                Directory.CreateDirectory(directory);
                var name = $"{Safe(info.Source.Member ?? "assertion")}-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.png";
                await page.ScreenshotAsync(new() { Path = Path.Combine(directory, name) }).ConfigureAwait(false);
            };

        /// <summary>
        /// Marks a failed assertion in the trace of <paramref name="context"/>: a group titled <c>❌</c> and the chain, at
        /// the line of the test that wrote it, holding the failure. Playwright has no way to attach a file to a trace; the
        /// page at that moment is in the trace itself when it records screenshots or snapshots
        /// (<c>Tracing.StartAsync(new() { Screenshots = true, Snapshots = true })</c>). A context that is not tracing
        /// ignores the group.
        /// </summary>
        public static Func<AssertionInfo, ValueTask> FailureInTrace(IBrowserContext context)
            => async info =>
            {
                if (info.Status != AssertionStatus.Failed) return;
                var location = string.IsNullOrEmpty(info.Source.File)
                    ? null
                    : new TracingGroupOptions { Location = new() { File = info.Source.File, Line = info.Source.Line, Column = 0 } };
                await context.Tracing.GroupAsync($"❌ {info.Chain}", location).ConfigureAwait(false);
                try
                {
                    var failure = (info.Exception as AssertionException)?.Body ?? info.Exception?.Message;
                    if (!string.IsNullOrEmpty(failure))
                    {
                        await context.Tracing.GroupAsync(failure).ConfigureAwait(false);
                        await context.Tracing.GroupEndAsync().ConfigureAwait(false);
                    }
                }
                finally
                {
                    await context.Tracing.GroupEndAsync().ConfigureAwait(false);
                }
            };

        private static string Safe(string name)
            => new(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
    }
}
