using Catchy;
using Catchy.Sdk;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyCoreTests.Assertions.Collections
{
    /// <summary>
    /// The capturing collection checks (<c>HasSingleItem(out item)</c> and the like) read the collection when the chain
    /// runs: an asynchronously provided or projected collection works, a skipped chain reads nothing, and a failing
    /// projection fails inside the chain.
    /// </summary>
    public class CaptureTests
    {
        public sealed class Store(Func<Task<List<int>>> load)
        {
            public int Reads { get; private set; }
            public Task<List<int>> LoadAsync() { Reads++; return load(); }
        }

        public sealed record Box(List<int>? Items);

        [Fact]
        public async Task An_asynchronously_provided_collection_is_captured_when_the_chain_runs()
        {
            var store = new Store(async () => { await Task.Yield(); return [5]; });

            await Check.That<Store>(store).Items().HasSingleItem(out var item);

            Assert.Equal(5, item.Value);
        }

        [Fact]
        public async Task Contains_with_a_predicate_captures_the_first_match_of_an_asynchronously_provided_collection()
        {
            var store = new Store(async () => { await Task.Yield(); return [1, 4, 6]; });

            await Check.That<Store>(store).Items().Contains(x => x > 3, out var match);

            Assert.Equal(4, match.Value);
        }

        [Fact]
        public async Task A_skipped_chain_does_not_read_the_collection()
        {
            var store = new Store(() => Task.FromResult(new List<int> { 1 }));

            await Check.That<Store>(store).When(false).Items().HasFirst(out var first);

            Assert.Equal(0, store.Reads);
            Assert.False(first.HasValue);
        }

        [Fact]
        public async Task A_failing_projection_fails_inside_the_chain_in_soft_mode()
        {
            var verify = new SoftAsserter();

            var chain = verify.That<Box>(new Box(null)).Lines().HasLast(out var last);
            await chain;

            Assert.Equal(1, verify.ErrorCount);
            Assert.False(last.HasValue);
        }

        [Fact]
        public async Task A_failed_capture_in_soft_mode_leaves_no_value()
        {
            var verify = new SoftAsserter();

            await verify.That(new[] { 1, 2 }).HasSingleItem(out var item);

            Assert.Equal(1, verify.ErrorCount);
            Assert.False(item.HasValue);
            var error = Assert.Throws<InvalidOperationException>(() => item.Value);
            Assert.Contains("HasValue", error.Message);
        }

        [Fact]
        public async Task A_failed_capture_shows_the_items_the_collection_held()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(new[] { 1, 2 }).HasSingleItem(out _));

            Assert.Contains("Expected exactly one item, but had 2: [1, 2]", message);
        }
    }

    internal static class CaptureTestExtensions
    {
        // What an extension author writes for a value that is only available asynchronously.
        public static ValueAssertions<IEnumerable<int>?> Items(this ValueAssertions<CaptureTests.Store> a)
        {
            a.Link("Items");
            return new ValueAssertions<IEnumerable<int>?>(a.GetPipeline(),
                async () => await a.GetValue().LoadAsync().ConfigureAwait(false));
        }

        // A projection that throws when the box has no items.
        public static ValueAssertions<IEnumerable<int>?> Lines(this ValueAssertions<CaptureTests.Box> a)
            => a.For(b => (IEnumerable<int>?)b.Items!.Select(x => x), "Lines");
    }
}
