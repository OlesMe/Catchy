using Catchy;
using Catchy.Sdk;
using CatchyPlaywrightTests.Support;
using static Catchy.StatelessAlias;

namespace CatchyPlaywrightTests.Assertions
{
    // Playwright's Expect through PwExpect: the browser evaluates and waits; a failure carries what the browser had.
    public sealed class PwExpectTests : PlaywrightTestFixture
    {
        private static readonly PwExpectOptions Quick = new() { TimeoutMs = 500 };

        protected override string InitialPageHtml => """
            <html><head><title>Todo</title></head><body>
              <h1 id="title">My  todos</h1>
              <input id="name" value="Ann" data-kind="person">
              <ul><li>a</li><li>b</li><li>c</li></ul>
              <p id="later" style="display:none">Saved</p>
              <script>setTimeout(() => { document.getElementById('later').style.display = 'block'; document.title = 'Done'; }, 300);</script>
            </body></html>
            """;

        [Test]
        public async Task A_state_that_holds_and_one_that_does_not()
        {
            var page = EnsurePage();

            var visible = await PwExpect.OnLocatorAsync(page.Locator("#title"), "to.be.visible", Quick);
            var hidden = await PwExpect.OnLocatorAsync(page.Locator("#title"), "to.be.hidden", Quick);
            var notHidden = await PwExpect.OnLocatorAsync(page.Locator("#title"), "to.be.hidden", new() { TimeoutMs = 500, IsNot = true });

            await Check.That(visible.Matches).IsTrue();
            await Check.That(hidden.Matches).IsFalse();
            await Check.That(notHidden.Passed).IsTrue(); // Playwright reports a negation that holds as "not matched"
        }

        [Test]
        public async Task Text_comes_back_as_the_browser_had_it()
        {
            var page = EnsurePage();

            var result = await PwExpect.OnLocatorAsync(page.Locator("#title"), "to.have.text",
                new() { TimeoutMs = 500, ExpectedText = [new() { Text = "Other", NormalizeWhiteSpace = true }] });

            await Check.That(result.Matches).IsFalse();
            await Check.That(result.ReceivedKnown).IsTrue();
            await Check.That(PwExpect.Format(result.Received)).Contains("My");
            await Check.That(result.ErrorMessage).Contains("Other");
        }

        [Test]
        public async Task Count_attribute_and_property()
        {
            var page = EnsurePage();

            var count = await PwExpect.OnLocatorAsync(page.Locator("li"), "to.have.count", new() { TimeoutMs = 500, ExpectedNumber = 3 });
            var attribute = await PwExpect.OnLocatorAsync(page.Locator("#name"), "to.have.attribute.value",
                new() { TimeoutMs = 500, ExpressionArg = "data-kind", ExpectedText = [new() { Text = "person" }] });
            var property = await PwExpect.OnLocatorAsync(page.Locator("#name"), "to.have.property",
                new() { TimeoutMs = 500, ExpressionArg = "value", ExpectedValue = "Ann" });

            await Check.That(count.Matches).IsTrue();
            await Check.That(attribute.Matches).IsTrue();
            await Check.That(property.Matches).IsTrue();
        }

        [Test]
        public async Task The_browser_waits_for_a_change()
        {
            var page = EnsurePage();

            var later = await PwExpect.OnLocatorAsync(page.Locator("#later"), "to.be.visible", new() { TimeoutMs = 3000 });
            var title = await PwExpect.OnFrameAsync(page.MainFrame, "to.have.title",
                new() { TimeoutMs = 3000, ExpectedText = [new() { Text = "Done", NormalizeWhiteSpace = true }] });

            await Check.That(later.Matches).IsTrue();
            await Check.That(title.Matches).IsTrue();
        }
    }
}
