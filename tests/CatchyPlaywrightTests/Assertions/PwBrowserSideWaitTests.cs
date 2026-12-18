using Catchy;
using CatchyPlaywrightTests.Support;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyPlaywrightTests.Assertions
{
    // Checks with messages of their own that wait in the browser through PwExpect: they hold, fail with the value the
    // browser had, wait for a change, and compare text as it is.
    public sealed class PwBrowserSideWaitTests : PlaywrightTestFixture
    {
        protected override string InitialPageHtml => """
            <html><head><title>Host</title></head><body>
              <p id="spaced">Hello   <b>World</b></p>
              <input id="name" value="Ann" required>
              <input id="free" readonly>
              <textarea id="limited" maxlength="12" tabindex="3">abc-123</textarea>
              <div id="box" style="height:20px; overflow:auto"><div style="height:200px">tall</div></div>
              <p id="later">Loading</p>
              <iframe name="child" srcdoc="<title>Inner Page</title><p>inside</p>"></iframe>
              <script>setTimeout(() => { document.getElementById('later').textContent = 'Saved'; }, 300);</script>
            </body></html>
            """;

        private const float Short = 300;

        [Test]
        public async Task Text_is_compared_as_it_is()
        {
            var page = EnsurePage();
            var spaced = page.Locator("#spaced");

            await Check.That(spaced).TextContentIs("Hello   World").And().TextContentContains("   World")
                .And().TextContentIsNot("Hello World").And().TextContentDoesNotContain("hello");
            await Check.That(spaced).InnerTextIs("Hello World").And().InnerTextContains("World").And().InnerTextIsNot("Hello")
                .And().InnerTextDoesNotContain("zz");
        }

        [Test]
        public async Task Ignoring_case_follows_the_settings()
        {
            var assert = Asserter.NewStateful(s => s.DefaultStringComparison = StringComparison.OrdinalIgnoreCase);
            var page = EnsurePage();

            await assert.That(page.Locator("#name")).InputValueIs("ann").And().InputValueContains("NN");
        }

        [Test]
        public async Task Values_attributes_count_and_scroll()
        {
            var page = EnsurePage();

            await Check.That(page.Locator("#name")).InputValueIs("Ann").And().InputValueIsNot("Bob").And().InputValueContains("n")
                .And().InputValueDoesNotContain("z").And().IsRequired().And().IsNotReadonly()
                .And().HasAttributePresent("value").And().DoesNotHaveAttributePresent("data-x").And().IsUnique();
            await Check.That(page.Locator("#free")).IsReadonly().And().IsNotRequired();
            await Check.That(page.Locator("input")).IsNotUnique();
            await Check.That(page.Locator("#box")).IsScrolledToTop();
            await page.EvaluateAsync("() => document.getElementById('box').scrollTop = 50");
            await Check.That(page.Locator("#box")).IsNotScrolledToTop();
        }

        [Test]
        public async Task The_browser_waits_for_a_change()
        {
            var page = EnsurePage();
            await Check.That(page.Locator("#later")).InnerTextIs("Saved").And().TextContentContains("Save");
        }

        [Test]
        public async Task Failures_say_what_the_browser_had()
        {
            var page = EnsurePage();

            var value = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(page.Locator("#name")).WithTimeout(Short).InputValueIs("Bob"));
            var unique = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(page.Locator("input")).WithTimeout(Short).IsUnique());
            var attribute = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(page.Locator("#name")).WithTimeout(Short).HasAttributePresent("data-x"));

            await Check.That(value).Contains("Expected input value \"Bob\", but was \"Ann\"");
            await Check.That(unique).Contains("Expected locator to match exactly 1 element, but matched 2");
            await Check.That(attribute).Contains("Expected attribute \"data-x\" to be present");
        }

        [Test]
        public async Task Patterns_maxlength_and_tabindex_wait_in_the_browser()
        {
            var page = EnsurePage();
            var limited = page.Locator("#limited");

            await Check.That(page.Locator("#later")).InnerTextMatches(new System.Text.RegularExpressions.Regex("^Sav"));
            await Check.That(limited).InputValueMatches(new System.Text.RegularExpressions.Regex(@"\d{3}$"))
                .And().InputValueDoesNotMatch(new System.Text.RegularExpressions.Regex("^x"))
                .And().HasMaxLength(12).And().DoesNotHaveMaxLength(5).And().HasTabIndex(3).And().DoesNotHaveTabIndex(0);

            var pattern = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(limited).WithTimeout(Short).InputValueMatches(new System.Text.RegularExpressions.Regex("^zz")));
            var maxLength = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(limited).WithTimeout(Short).HasMaxLength(5));

            await Check.That(pattern).Contains("Expected input value to match /^zz/, but was \"abc-123\"");
            await Check.That(maxLength).Contains("Expected maxlength = 5, but was \"12\"");
        }

        [Test]
        public async Task A_child_frames_url_and_title()
        {
            var page = EnsurePage();
            await page.Locator("iframe").WaitForAsync();
            var frame = page.Frame("child")!;
            await frame.Locator("p").WaitForAsync();

            await Check.That(frame).HasTitle("Inner Page").And().DoesNotHaveTitle("Host").And().HasTitle()
                .And().HasUrl("about:srcdoc").And().UrlContains("srcdoc").And().UrlDoesNotContain("http").And().DoesNotHaveUrl("about:blank");
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(frame).WithTimeout(Short).HasTitle("Other"));
            await Check.That(message).Contains("Expected frame title = \"Other\", but was \"Inner Page\"");
        }
    }
}
