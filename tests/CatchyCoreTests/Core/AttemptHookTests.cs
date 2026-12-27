using Catchy;
using CatchyTestHelpers;

namespace CatchyCoreTests.Core
{
    /// <summary>
    /// A polled or retried chain reports its outcome to OnAssertion once, from the last attempt; each failed attempt goes
    /// to OnInterimError.
    /// </summary>
    public class AttemptHookTests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(300);
        private static readonly TimeSpan Every = TimeSpan.FromMilliseconds(50);

        private static Func<Task> Failing => async () => { await Task.Yield(); throw new InvalidOperationException("not yet"); };

        private sealed class Seen
        {
            public List<AssertionStatus> Results { get; } = [];
            public List<Exception> Attempts { get; } = [];
            public List<AssertionInfo> Soft { get; } = [];

            public void Configure(AssertionSettings s)
            {
                s.OnAssertion = [i => { Results.Add(i.Status); return default; }];
                s.OnInterimError = [(ex, _) => { Attempts.Add(ex); return default; }];
                s.OnSoftFailure = [i => { Soft.Add(i); return default; }];
            }
        }

        [Fact]
        public async Task A_chain_that_never_passes_is_reported_failed_once()
        {
            var seen = new Seen();
            var assert = Asserter.NewStateful(seen.Configure);

            var thrown = await Assert.ThrowsAsync<AssertionException>(async () =>
                await assert.That(Failing).DoesNotThrow().Within(Timeout, Every));

            Assert.Equal([AssertionStatus.Failed], seen.Results);
            Assert.True(seen.Attempts.Count > 1, $"{seen.Attempts.Count} attempt(s)");
            // The thrown failure is the last attempt's, with a first line telling how the attempts went.
            var last = Assert.IsType<AssertionException>(seen.Attempts[^1]);
            Assert.Equal(last.Chain, thrown.Chain);
            Assert.EndsWith(last.Body!, thrown.Body);
            Assert.StartsWith($"Failed {seen.Attempts.Count} attempts in ", thrown.Body);
        }

        [Fact]
        public async Task A_chain_that_passes_late_is_reported_passed_once()
        {
            var seen = new Seen();
            var assert = Asserter.NewStateful(seen.Configure);
            var calls = 0;

            await assert.That(async () => { await Task.Yield(); if (++calls < 3) throw new InvalidOperationException(); })
                .DoesNotThrow().WithRetry(5, Every);

            Assert.Equal([AssertionStatus.Passed], seen.Results);
            Assert.Equal(2, seen.Attempts.Count);
        }

        [Fact]
        public async Task A_soft_chain_is_reported_once_to_each_hook()
        {
            var seen = new Seen();
            var assert = Asserter.NewStateful(seen.Configure);

            await assert.Soft.That(Failing).DoesNotThrow().Within(Timeout, Every);

            Assert.Equal([AssertionStatus.Failed], seen.Results);
            Assert.Single(seen.Soft);
            Assert.True(seen.Attempts.Count > 1, $"{seen.Attempts.Count} attempt(s)");
            await Assert.ThrowsAsync<AggregateAssertionException>(() => assert.Soft.SoftState.FlushIfNeeded());
        }

        [Fact]
        public async Task A_chain_run_once_has_no_interim_errors()
        {
            var seen = new Seen();
            var assert = Asserter.NewStateful(seen.Configure);

            await Assert.ThrowsAsync<AssertionException>(async () => await assert.That(Failing).DoesNotThrow());

            Assert.Equal([AssertionStatus.Failed], seen.Results);
            Assert.Empty(seen.Attempts);
        }
    }
}
