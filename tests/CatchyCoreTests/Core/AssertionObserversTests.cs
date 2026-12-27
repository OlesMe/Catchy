using System.Runtime.CompilerServices;
using Catchy;
using Catchy.Sdk;

namespace CatchyCoreTests.Core
{
    /// <summary>Observers are process-wide and tests run in parallel, so each test keeps only the assertions of its own method.</summary>
    public class AssertionObserversTests
    {
        private static (IDisposable Subscription, List<AssertionInfo> Seen) Observe([CallerMemberName] string test = "")
        {
            var seen = new List<AssertionInfo>();
            return (AssertionObservers.Add(info =>
            {
                if (info.Source.Member == test) seen.Add(info);
                return default;
            }), seen);
        }

        [Fact]
        public async Task Sees_asserters_that_do_not_take_the_global_settings()
        {
            var early = Asserter.NewStateful();
            var (subscription, seen) = Observe();
            using var _ = subscription;

            await early.That(1).Is(1);
            await Asserter.NewStateful(new AssertionSettings()).That(2).Is(2);
            await Asserter.NewStateful(s => s.OnAssertion = [_ => default]).That(3).Is(3);
            await Asserter.NewSoft(new AssertionSettings()).That(4).Is(4);
            await Asserter.DefaultStateless.That(5).Is(5);

            Assert.Equal([1, 2, 3, 4, 5], seen.Select(i => i.Actual));
        }

        [Fact]
        public async Task Sees_each_result_once_failed_and_soft_ones_included()
        {
            var (subscription, seen) = Observe();
            using var _ = subscription;

            await Assert.ThrowsAsync<AssertionException>(async () => await Asserter.NewStateful().That(1).Is(2));
            await Asserter.NewSoft(new AssertionSettings()).That(3).Is(4);

            Assert.Equal([1, 3], seen.Select(i => i.Actual));
            Assert.All(seen, i => Assert.Equal(AssertionStatus.Failed, i.Status));
        }

        [Fact]
        public async Task Is_called_until_its_own_subscription_is_disposed()
        {
            var calls = 0;
            Func<AssertionInfo, ValueTask> observer = info =>
            {
                if (info.Source.Member == nameof(Is_called_until_its_own_subscription_is_disposed)) calls++;
                return default;
            };
            var first = AssertionObservers.Add(observer);
            var second = AssertionObservers.Add(observer);
            var assert = Asserter.NewStateful();

            await assert.That(1).Is(1);
            first.Dispose();
            first.Dispose();
            await assert.That(1).Is(1);
            second.Dispose();
            await assert.That(1).Is(1);

            Assert.Equal(3, calls);
        }

        [Fact]
        public async Task An_exception_is_that_of_an_OnAssertion_hook_and_the_other_hooks_still_run()
        {
            var hookRan = false;
            using var _ = AssertionObservers.Add(info =>
                info.Source.Member == nameof(An_exception_is_that_of_an_OnAssertion_hook_and_the_other_hooks_still_run)
                    ? throw new InvalidOperationException("tracer down")
                    : default);
            var assert = Asserter.NewStateful(s => s.OnAssertion = [_ => { hookRan = true; return default; }]);

            var ex = await Assert.ThrowsAsync<HookException>(async () => await assert.That(1).Is(1));

            Assert.Equal("OnAssertion", ex.Hook);
            Assert.Contains("tracer down", ex.Message);
            Assert.True(hookRan);
        }
    }
}
