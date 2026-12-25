using Catchy;
using CatchyPlaywrightTests.Support;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyPlaywrightTests.Assertions
{
    // Checks Expect has no expression for, run by Catchy's own script in the browser: they hold, fail with the value the
    // browser had, wait for a change, find an element that was replaced, and work on a page that forbids scripts.
    public sealed class PwElementScriptTests : PlaywrightTestFixture
    {
        protected override string InitialPageHtml => """
            <html><head><meta http-equiv="Content-Security-Policy" content="script-src 'none'"><title>Script checks</title></head><body>
              <div id="card" data-state="new" style="width:120px; height:40px; opacity:0.5; color:rgb(255, 0, 0)"><b>Bold</b> text</div>
              <div id="gone" style="display:none">hidden</div>
              <div id="scroller" style="height:20px; overflow:auto"><div style="height:200px">tall</div></div>
              <select id="fruit"><option value="a">Apple</option><option value="b" selected>Banana</option></select>
              <ul id="list"><li>one</li><li>two</li></ul>
            </body></html>
            """;

        private const float Short = 300;

        [Test]
        public async Task Element_checks_hold()
        {
            var page = EnsurePage();
            var card = page.Locator("#card");

            await Check.That(card).InnerHtmlContains("<b>Bold</b>").And().InnerHtmlDoesNotContain("<i>")
                .And().HasBoundingBox().And().HasWidth(120).And().HasHeight(40, 0.5f).And().DoesNotHaveWidth(10)
                .And().HasOpacity(0.5).And().DoesNotHaveOpacity(1)
                .And().HasComputedStyle("color", "rgb(255, 0, 0)").And().DoesNotHaveComputedStyle("color", "blue")
                .And().EvalIsTruthy("el => el.dataset.state === 'new'").And().EvalIsFalsy("el => el.hidden")
                .And().EvalIs("el => el.dataset.state", "new").And().EvalIsNot("el => el.id", "other");
            await Check.That(page.Locator("#gone")).DoesNotHaveBoundingBox();
            await Check.That(page.Locator("#fruit")).HasSelectedOption("Banana").And().HasSelectedOption("b").And().DoesNotHaveSelectedOption("Apple");
            await Check.That(page.Locator("#scroller")).IsNotScrolledToBottom();
            await Check.That(page.Locator("#list li")).CountGreaterThan(1).And().CountLessThan(3).And().CountInRange(2, 2)
                .And().CountNotInRange(3, 5).And().CountNotGreaterThan(2).And().CountNotLessThan(2);
        }

        [Test]
        public async Task Ignoring_case_follows_the_settings()
        {
            var assert = Asserter.NewStateful(s => s.DefaultStringComparison = StringComparison.OrdinalIgnoreCase);
            var page = EnsurePage();

            await assert.That(page.Locator("#card")).InnerHtmlContains("<B>BOLD</B>").And().EvalIs("el => el.dataset.state", "NEW");
            await assert.That(page.Locator("#fruit")).HasSelectedOption("banana");
        }

        [Test]
        public async Task Failures_say_what_the_browser_had()
        {
            var page = EnsurePage();
            var card = page.Locator("#card");

            var width = await TestHelpers.ShouldFailWithMessageAsync(async () => await Check.That(card).WithTimeout(Short).HasWidth(50));
            var opacity = await TestHelpers.ShouldFailWithMessageAsync(async () => await Check.That(card).WithTimeout(Short).HasOpacity(1, 0));
            var style = await TestHelpers.ShouldFailWithMessageAsync(async () => await Check.That(card).WithTimeout(Short).HasComputedStyle("color", "blue"));
            var eval = await TestHelpers.ShouldFailWithMessageAsync(async () => await Check.That(card).WithTimeout(Short).EvalIs("el => el.dataset.state", "old"));
            var selected = await TestHelpers.ShouldFailWithMessageAsync(async () => await Check.That(page.Locator("#fruit")).WithTimeout(Short).HasSelectedOption("Cherry"));
            var count = await TestHelpers.ShouldFailWithMessageAsync(async () => await Check.That(page.Locator("#list li")).WithTimeout(Short).CountGreaterThan(2));
            var html = await TestHelpers.ShouldFailWithMessageAsync(async () => await Check.That(card).WithTimeout(Short).InnerHtmlContains("<i>"));
            var noBox = await TestHelpers.ShouldFailWithMessageAsync(async () => await Check.That(page.Locator("#gone")).WithTimeout(Short).HasWidth(10));

            await Check.That(width).Contains("Expected element width 50±0, but was 120");
            await Check.That(opacity).Contains("Expected opacity 1±0, but was \"0.5\"");
            await Check.That(style).Contains("Expected computed style 'color' = \"blue\", but was \"rgb(255, 0, 0)\"");
            await Check.That(eval).Contains("Expected eval(el => el.dataset.state) = \"old\", but was \"new\"");
            await Check.That(selected).Contains("Expected selected option \"Cherry\", but text was \"Banana\" / value was \"b\"");
            await Check.That(count).Contains("Expected locator count > 2, but was 2");
            await Check.That(html).Contains("Expected inner HTML to contain \"<i>\"");
            await Check.That(noBox).Contains("Expected element width 10±0, but was not rendered");
        }

        [Test]
        public async Task Several_elements_are_a_strict_mode_violation()
        {
            var page = EnsurePage();

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(page.Locator("#list li")).WithTimeout(Short).InnerHtmlContains("one"));

            await Check.That(message).Contains("Expected inner HTML to contain \"one\"").And().Contains("strict mode violation: the locator resolved to 2 elements");
        }

        [Test]
        public async Task A_failing_expression_is_part_of_the_failure()
        {
            var page = EnsurePage();

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(page.Locator("#card")).WithTimeout(Short).EvalIsTruthy("el => el.missing.deeper"));

            await Check.That(message).Contains("Expected eval(el => el.missing.deeper) to be truthy").And().Contains("TypeError");
        }

        [Test]
        public async Task The_browser_waits_for_a_change()
        {
            var page = EnsurePage();
            await page.EvaluateAsync("() => setTimeout(() => { const c = document.getElementById('card'); c.style.width = '200px'; c.dataset.state = 'done'; }, 300)");

            await Check.That(page.Locator("#card")).HasWidth(200).And().EvalIs("el => el.dataset.state", "done");
        }

        [Test]
        public async Task A_replaced_element_is_found_again()
        {
            var page = EnsurePage();
            await page.EvaluateAsync("""
                () => setTimeout(() => {
                  const fresh = document.createElement('div');
                  fresh.id = 'card';
                  fresh.innerHTML = '<i>Rendered</i> again';
                  document.getElementById('card').replaceWith(fresh);
                }, 300)
                """);

            await Check.That(page.Locator("#card")).InnerHtmlContains("<i>Rendered</i>");
        }

        [Test]
        public async Task A_count_is_polled_until_it_holds()
        {
            var page = EnsurePage();
            await page.EvaluateAsync("() => setTimeout(() => document.getElementById('list').append(document.createElement('li')), 300)");

            await Check.That(page.Locator("#list li")).CountGreaterThan(2);
        }

        [Test]
        public async Task An_element_that_appears_later_is_waited_for()
        {
            var page = EnsurePage();
            await page.EvaluateAsync("""
                () => setTimeout(() => {
                  const late = document.createElement('div');
                  late.id = 'late';
                  late.style.height = '30px';
                  document.body.append(late);
                }, 300)
                """);

            await Check.That(page.Locator("#late")).HasHeight(30);
        }

        [Test]
        public async Task Scrolled_to_bottom()
        {
            var page = EnsurePage();
            await page.EvaluateAsync("() => setTimeout(() => { const s = document.getElementById('scroller'); s.scrollTop = s.scrollHeight; }, 200)");

            await Check.That(page.Locator("#scroller")).IsScrolledToBottom();
        }
    }
}
