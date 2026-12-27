using Catchy;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyCoreTests.Core
{
    /// <summary>During(duration, every): the chain is run again and again and must pass every time.</summary>
    public class DuringTests
    {
        private static readonly TimeSpan Length = TimeSpan.FromMilliseconds(200);
        private static readonly TimeSpan Every = TimeSpan.FromMilliseconds(20);

        [Fact]
        public async Task A_chain_that_holds_runs_until_the_time_is_up()
        {
            var calls = 0;

            await Check.That(async () => { await Task.Yield(); calls++; }).DoesNotThrow().During(Length, Every);

            await Check.That(calls).IsGreaterThan(3);
        }

        [Fact]
        public async Task The_first_failed_attempt_ends_it_and_says_how_long_it_held()
        {
            var calls = 0;

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(async () => { await Task.Yield(); if (++calls == 3) throw new InvalidOperationException("banner shown"); })
                    .DoesNotThrow().During(TimeSpan.FromSeconds(5), Every));

            AssertionFailureAsserts.ContainsAll(message, "During(", "Held for ", " ms of 5000 ms, then attempt 3 failed:", "banner shown");
            await Check.That(calls).Is(3);
        }

        [Fact]
        public async Task A_function_with_a_result_can_be_held()
        {
            var calls = 0;

            await Check.That(async () => { await Task.Yield(); return ++calls; }).Succeeds().During(Length, Every);

            await Check.That(calls).IsGreaterThan(3);
        }

        [Fact]
        public async Task A_condition_must_stay_true_and_its_failure_shows_the_parts()
        {
            var queue = new Queue<int>();
            var checks = 0;
            // The third evaluation finds an item in the queue.
            Func<bool> poll = () =>
            {
                if (++checks == 3) queue.Enqueue(1);
                return true;
            };

            await Check.Holds(() => queue.Count == 0).During(Length, Every);

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.Holds(() => poll() && queue.Count == 0).During(TimeSpan.FromSeconds(5), Every));

            AssertionFailureAsserts.ContainsAll(message, "then attempt 3 failed:", "  queue.Count      = 1");
            await Check.That(message).DoesNotContain("Func<bool>");
        }

        [Fact]
        public async Task Hooks_see_the_outcome_once_and_no_interim_errors()
        {
            var results = new List<AssertionStatus>();
            var interim = 0;
            var assert = Asserter.NewStateful(s =>
            {
                s.OnAssertion = [i => { results.Add(i.Status); return default; }];
                s.OnInterimError = [(_, _) => { interim++; return default; }];
            });
            var calls = 0;

            await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await assert.That(async () => { await Task.Yield(); if (++calls == 2) throw new InvalidOperationException(); })
                    .DoesNotThrow().During(TimeSpan.FromSeconds(5), Every));

            await Check.That(results).IsSequenceEqualTo([AssertionStatus.Failed]);
            await Check.That(interim).Is(0);
        }

        [Fact]
        public async Task A_soft_chain_collects_the_failure_once()
        {
            var soft = new SoftAsserter();
            var calls = 0;

            await soft.That(async () => { await Task.Yield(); if (++calls == 2) throw new InvalidOperationException(); })
                .DoesNotThrow().During(TimeSpan.FromSeconds(5), Every);

            await Check.That(soft.ErrorCount).Is(1);
        }
    }
}
