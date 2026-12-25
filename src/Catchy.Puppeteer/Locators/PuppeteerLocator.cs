using PuppeteerSharp;

namespace Catchy
{
    /// <summary>
    /// A Playwright selector on a Puppeteer page (<c>role=button[name="Save"]</c>, <c>text=Saved</c>, CSS, <c>&gt;&gt;</c>
    /// chaining, <c>nth=</c>), resolved again in the browser on every attempt of a check. Made by
    /// <see cref="PuppeteerPageAssertionsExtensions.Locator"/>.
    /// </summary>
    public sealed class PuppeteerLocator
    {
        public PuppeteerLocator(IPage page, string selector)
        {
            Page = page ?? throw new ArgumentNullException(nameof(page));
            Selector = selector ?? throw new ArgumentNullException(nameof(selector));
        }

        public IPage Page { get; }

        public string Selector { get; }

        public override string ToString() => Selector;
    }
}
