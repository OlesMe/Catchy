using Catchy;
using CatchyPlaywrightTests.Support;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyPlaywrightTests.Assertions
{
    public sealed class PwLazyAndParallelTests : PlaywrightTestFixture
    {
        [Test]
        public async Task DefaultTimeout_UsedWhenWithTimeoutNotCalled()
        {
            await UseDynamicPageAsync();
            var page = EnsurePage();

            await Check.That(page.Locator("#title")).HasText("stable-title");
        }

        [Test]
        public async Task TimeoutModifier_AppliedLazily_WhenSetAfterAssertion()
        {
            await UseDynamicPageAsync();
            var page = EnsurePage();

            await Check.That(page.Locator("#late-element"))
                .IsVisible()
                .WithTimeout(1200);
        }

        [Test]
        public async Task IgnoringCase_WithTimeoutModifier_BothAppliedLazily()
        {
            await UseDynamicPageAsync();
            var page = EnsurePage();

            await Check.That(page.Locator("#title"))
                .ContainsText("TITLE")
                .IgnoringCase()
                .WithTimeout(1200);

            var failMessage = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(page.Locator("#title"))
                    .ContainsText("MISSING-TOKEN")
                    .IgnoringCase()
                    .WithTimeout(1200));

            await Check.That(failMessage).Contains(".ContainsText(\"MISSING-TOKEN\")");
            await Check.That(failMessage).Contains(".IgnoringCase()");
            await Check.That(failMessage).Contains(".WithTimeout(1200)");
        }

        [Test]
        public async Task MultipleModifiers_ChainedAtEnd_AppliedCorrectly()
        {
            await UseDynamicPageAsync();
            var page = EnsurePage();

            await Check.That(page.Locator("#title"))
                .ContainsText("TITLE")
                .IgnoringCase()
                .UsingInnerText()
                .WithTimeout(1200);

            var failMessage = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(page.Locator("#title"))
                    .ContainsText("MISSING-TOKEN")
                    .IgnoringCase()
                    .UsingInnerText()
                    .WithTimeout(1200));

            await Check.That(failMessage).Contains(".ContainsText(\"MISSING-TOKEN\")");
            await Check.That(failMessage).Contains(".IgnoringCase()");
            await Check.That(failMessage).Contains(".UsingInnerText()");
            await Check.That(failMessage).Contains(".WithTimeout(1200)");
        }

        [Test]
        public async Task LazyEvaluation_MultipleAssertions_EachUsesOwnSlot()
        {
            await UseDynamicPageAsync();
            var page = EnsurePage();
            var title = page.Locator("#title");

            // Try with very short timeout - should fail because "stable-title" appears at 1100ms
            var failMessage = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(title)
                    .HasText("stable-title")
                    .WithTimeout(50)); // Much shorter to avoid race

            await Check.That(failMessage).Contains("Locator expected to have text 'stable-title'");
            // Playwright's call log shows the timeout the check used.
            await Check.That(failMessage).Contains("with timeout 50ms");

            // Now with sufficient timeout - should pass
            await Check.That(title)
                .HasText("stable-title")
                .WithTimeout(2200);
        }

        [Test]
        public async Task StatefulAsserter_TimeoutModifier_AppliedLazily()
        {
            await UseDynamicPageAsync();
            var page = EnsurePage();
            var assert = Asserter.NewStateful();

            await assert.That(page.Locator("#late-element"))
                .IsVisible()
                .WithTimeout(1200);
        }

        [Test]
        public async Task SoftAsserter_TimeoutModifier_AppliedToEachAssertion()
        {
            await UseDynamicPageAsync();
            var page = EnsurePage();
            var verify = Asserter.NewSoft();
            var title = page.Locator("#title");

            await verify.That(title)
                .HasText("stable-title")
                .WithTimeout(2500);

            await Check.That(verify.HasFailures).IsFalse();
            await Check.That(verify.ErrorCount).Is(0);

            await verify.That(title)
                .HasText("never-happens")
                .WithTimeout(150);

            await Check.That(verify.HasFailures).IsTrue();
            await Check.That(verify.ErrorCount).Is(1);
            await Check.That(verify.Errors).HasCount(1);
            await Check.That(verify.Errors[0].Message).Contains("never-happens");
            await Check.That(verify.Errors[0].Message).Contains("timeout 150").IgnoringCase();
        }

        [Test]
        public async Task ParallelAssertions_MultipleThreads()
        {
            var tasks = Enumerable.Range(1, 16)
                .Select(async i => await Check.That($"value-{i}").Contains("value"));

            await Task.WhenAll(tasks);
        }
    }
}
