using System.Runtime.CompilerServices;
using PuppeteerSharp;

namespace Catchy.Sdk
{
    /// <summary>
    /// Playwright's injected script (selector engines, ARIA, <c>expect</c>), vendored from <c>playwright-core</c> by
    /// <c>scripts/sync-playwright.cs</c> (version in <see cref="Version"/>). It is installed once per page: into the current
    /// document and, through <c>EvaluateExpressionOnNewDocumentAsync</c>, into every document after it, before the page's own
    /// scripts and whatever its Content-Security-Policy says. It lives in the page's main world under a symbol key.
    /// </summary>
    public static class PlaywrightInjected
    {
        /// <summary>The expression that gives the installed script: <c>globalThis[Symbol.for('catchy.playwright.injected')]</c>.</summary>
        public const string Instance = "globalThis[Symbol.for('catchy.playwright.injected')]";

        private static readonly Lazy<string> Source = new(() => Read("injectedScript.js"));
        private static readonly Lazy<string> VersionText = new(() => Read("VERSION").Trim());
        private static readonly ConditionalWeakTable<IPage, Task> Installed = new();

        /// <summary>The <c>playwright-core</c> version the script was taken from.</summary>
        public static string Version => VersionText.Value;

        /// <summary>Installs the script into <paramref name="page"/> unless it is there already.</summary>
        public static Task EnsureAsync(IPage page)
        {
            if (page is null) throw new ArgumentNullException(nameof(page));
            lock (Installed)
            {
                if (Installed.TryGetValue(page, out var installed) && !installed.IsFaulted) return installed;
                Installed.Remove(page);
                var task = InstallAsync(page);
                Installed.Add(page, task);
                return task;
            }
        }

        private static async Task InstallAsync(IPage page)
        {
            var install = InstallExpression(page.Browser.BrowserType == SupportedBrowser.Firefox ? "firefox" : "chromium");
            await page.EvaluateExpressionOnNewDocumentAsync(install).ConfigureAwait(false);
            await page.EvaluateExpressionAsync(install).ConfigureAwait(false);
        }

        private static string InstallExpression(string browserName) => $$"""
            (() => {
              const key = Symbol.for('catchy.playwright.injected');
              if (globalThis[key]) return;
              const module = {};
              {{Source.Value}}
              globalThis[key] = new (module.exports.InjectedScript())(globalThis, {
                isUnderTest: false, sdkLanguage: 'csharp', frameSeq: 0, testIdAttributeName: 'data-testid', stableRafCount: 1,
                browserName: '{{browserName}}', shouldPrependErrorPrefix: false, isUtilityWorld: false, customEngines: []
              });
            })()
            """;

        private static string Read(string name)
        {
            using var stream = typeof(PlaywrightInjected).Assembly.GetManifestResourceStream("Catchy.Puppeteer.Vendor.Playwright." + name)
                ?? throw new InvalidOperationException($"The embedded Playwright file '{name}' is missing from Catchy.Puppeteer.");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
    }
}
