using PuppeteerSharp;

namespace Catchy
{
    /// <summary>Ready hooks for the asserter's settings.</summary>
    public static class PuppeteerHooks
    {
        /// <summary>
        /// A hook for <see cref="AssertionSettings.OnAssertion"/>, which sees every failure once, soft ones included, that saves
        /// a screenshot of <paramref name="page"/> into <paramref name="directory"/> when an assertion fails, named after
        /// the test method and the time:
        /// <c>Asserter.NewStateful(s =&gt; s.OnAssertion = [PuppeteerHooks.ScreenshotOnFailure(page, "screenshots")])</c>.
        /// </summary>
        public static Func<AssertionInfo, ValueTask> ScreenshotOnFailure(IPage page, string directory)
            => async info =>
            {
                if (info.Status != AssertionStatus.Failed) return;
                Directory.CreateDirectory(directory);
                var name = $"{Safe(info.Source.Member ?? "assertion")}-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.png";
                await page.ScreenshotAsync(Path.Combine(directory, name)).ConfigureAwait(false);
            };

        private static string Safe(string name)
            => new(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
    }
}
