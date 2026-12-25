using Catchy;
using PuppeteerSharp;
using static Catchy.StatelessAlias;

namespace CatchyPuppeteerTests;

// Playwright selectors and Playwright's expect on a Puppeteer page, through Playwright's injected script. The page forbids
// scripts (Content-Security-Policy), so every change comes from the test.
[NotInParallel]
public class PuppeteerLocatorTests
{
    private static IBrowser _browser = null!;
    private IPage _page = null!;
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(400);

    private const string Html = """
        <html><head><meta http-equiv="Content-Security-Policy" content="script-src 'none'"><title>Locators</title></head><body>
          <div id="app"><button aria-label="Save" class="btn primary" data-state="idle">Saving   ...</button></div>
          <label>Name <input id="name" value="Ann"></label>
          <input id="agree" type="checkbox" aria-label="Agree">
          <button disabled>Off</button>
          <p id="note" style="display:none">Hidden note</p>
          <ul><li>a</li><li>b</li><li>c</li></ul>
        </body></html>
        """;

    [Before(Class)]
    public static async Task Launch()
    {
        await new BrowserFetcher().DownloadAsync();
        _browser = await Puppeteer.LaunchAsync(new LaunchOptions { Headless = true });
    }

    [After(Class)]
    public static async Task Close() => await _browser.DisposeAsync();

    [Before(Test)]
    public async Task Open()
    {
        _page = await _browser.NewPageAsync();
        await _page.SetContentAsync(Html);
    }

    [After(Test)]
    public async Task Dispose() => await _page.DisposeAsync();

    private static async Task<string> FailureOf(Func<Task> assertion)
    {
        try { await assertion(); }
        catch (AssertionException e) { return e.Message; }
        throw new InvalidOperationException("The assertion passed, but a failure was expected.");
    }

    private Task Later(string script) => _page.EvaluateExpressionAsync($"setTimeout(() => {{ {script} }}, 300)");

    [Test]
    public async Task Playwright_selectors_and_expect_hold()
    {
        await Check.That(_page).Locator("role=button[name=\"Save\"]").IsVisible().And().IsEnabled().And().HasText("Saving ...")
            .And().ContainsText("Saving").And().HasClass("primary").And().HasAttribute("data-state", "idle").And().HasAttribute("class");
        await Check.That(_page).Locator("role=textbox[name=\"Name\"]").HasValue("Ann");
        await Check.That(_page).Locator("text=Off").IsDisabled();
        await Check.That(_page).Locator("role=checkbox[name=\"Agree\"]").IsNotChecked();
        await Check.That(_page).Locator("#note").IsHidden();
        await Check.That(_page).Locator("#missing").IsHidden();
        await Check.That(_page).Locator("li").HasCount(3);
        await Check.That(_page).Locator("li >> nth=1").HasText("b");
        await Check.That(new PuppeteerLocator(_page, "ul >> text=c")).IsVisible();
    }

    [Test]
    public async Task The_selector_is_resolved_again_after_a_re_render()
    {
        await Later("document.getElementById('app').innerHTML = '<button aria-label=\"Save\">Saved</button>'");

        await Check.That(_page).Locator("role=button[name=\"Save\"]").HasText("Saved");
    }

    [Test]
    public async Task Checks_wait_for_a_change()
    {
        await Later("document.getElementById('agree').checked = true; document.getElementById('note').style.display = 'block'; document.querySelector('ul').append(document.createElement('li'))");

        await Check.That(_page).Locator("role=checkbox[name=\"Agree\"]").IsChecked();
        await Check.That(_page).Locator("#note").IsVisible();
        await Check.That(_page).Locator("li").HasCount(4);
    }

    [Test]
    public async Task The_script_is_there_after_a_navigation()
    {
        await _page.GoToAsync("data:text/html,<meta http-equiv=\"Content-Security-Policy\" content=\"script-src 'none'\"><h1>Next page</h1>");

        await Check.That(_page).Locator("role=heading[name=\"Next page\"]").IsVisible();
    }

    [Test]
    public async Task Failures_say_what_the_browser_had()
    {
        var text = await FailureOf(async () => await Check.That(_page).WithTimeout(Short).Locator("role=button[name=\"Save\"]").HasText("Saved"));
        var missing = await FailureOf(async () => await Check.That(_page).WithTimeout(Short).Locator("#missing").IsVisible());
        var count = await FailureOf(async () => await Check.That(_page).WithTimeout(Short).Locator("li").HasCount(2));
        var value = await FailureOf(async () => await Check.That(_page).Locator("#name").WithTimeout(Short).HasValue("Bob"));

        await Check.That(text).Contains("Expected locator \"role=button[name=\"Save\"]\" to have text \"Saved\", but the text was \"Saving   ...\" within 400 ms");
        await Check.That(missing).Contains("Expected locator \"#missing\" to be visible, but no element matched within 400 ms");
        await Check.That(count).Contains("Expected locator \"li\" to match 2 element(s), but it matched 3 within 400 ms");
        await Check.That(value).Contains("Expected locator \"#name\" to have value \"Bob\", but the value was \"Ann\" within 400 ms");
    }

    [Test]
    public async Task Several_elements_are_a_strict_mode_violation()
    {
        var message = await FailureOf(async () => await Check.That(_page).WithTimeout(Short).Locator("li").HasText("a"));

        await Check.That(message).Contains("Expected locator \"li\" to have text \"a\"").And().Contains("strict mode violation");
    }

    [Test]
    public async Task Text_comparison_follows_the_asserter_settings()
    {
        var assert = Asserter.NewStateful(s => s.DefaultStringComparison = StringComparison.OrdinalIgnoreCase);

        await assert.That(_page).Locator("role=button[name=\"Save\"]").HasText("SAVING ...");
    }
}
