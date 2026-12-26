using System.Collections;
using Catchy;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyCoreTests.Assertions.Collections
{
    /// <summary>
    /// <c>That(() => sequence)</c> over an <c>IAsyncEnumerable&lt;T&gt;</c>: the sequence is created and read once, when the
    /// chain runs, and the collection assertions apply to the items read.
    /// </summary>
    public class AsyncEnumerableTests
    {
        private sealed class Source(params int[] items)
        {
            public int Enumerations { get; private set; }

            public async IAsyncEnumerable<int> ReadAsync()
            {
                Enumerations++;
                foreach (var item in items)
                {
                    await Task.Yield();
                    yield return item;
                }
            }
        }

        private static IAsyncEnumerable<int> NoStream() => throw new InvalidOperationException("no stream");

        private static async IAsyncEnumerable<int> FailAfterOne()
        {
            await Task.Yield();
            yield return 1;
            throw new InvalidOperationException("stream broke");
        }

        // Both IEnumerable<T> and IAsyncEnumerable<T>, as an EF Core DbSet is.
        private sealed class Both : IEnumerable<int>, IAsyncEnumerable<int>
        {
            public bool ReadAsync { get; private set; }
            public IEnumerator<int> GetEnumerator() => new List<int> { 1, 2 }.GetEnumerator();
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            public IAsyncEnumerator<int> GetAsyncEnumerator(CancellationToken cancellationToken = default)
            {
                ReadAsync = true;
                return Items().GetAsyncEnumerator(cancellationToken);
            }

            private static async IAsyncEnumerable<int> Items()
            {
                await Task.Yield();
                yield return 1;
                yield return 2;
            }
        }

        [Fact]
        public async Task Collection_assertions_apply_to_the_items_read()
        {
            var source = new Source(1, 2, 3);

            await Check.That(() => source.ReadAsync())
                .HasCountOf(3).And().Contains(2).And().IsEquivalentTo(new[] { 3, 2, 1 }).And().IsInAscendingOrder();
        }

        [Fact]
        public async Task The_sequence_is_read_once_when_the_chain_runs()
        {
            var source = new Source(1, 2, 3);

            var chain = Check.That(() => source.ReadAsync()).IsNotEmpty().And().HasCountOf(3).And().Contains(3);
            Assert.Equal(0, source.Enumerations);

            await chain;
            Assert.Equal(1, source.Enumerations);
        }

        [Fact]
        public async Task A_skipped_chain_does_not_read_the_sequence()
        {
            var source = new Source(1);

            await Check.That(() => source.ReadAsync()).When(false).IsEmpty();

            Assert.Equal(0, source.Enumerations);
        }

        [Fact]
        public async Task A_failure_shows_the_items_read()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(() => new Source(1, 2, 3).ReadAsync()).HasCountOf(2));

            Assert.Contains("Expected 2 item(s), but had 3: [1, 2, 3]", message);
        }

        [Fact]
        public async Task An_item_is_captured_from_the_sequence()
        {
            await Check.That(() => new Source(7).ReadAsync()).HasSingleItem(out var item);

            Assert.Equal(7, item.Value);
        }

        [Fact]
        public async Task A_null_sequence_fails_as_a_null_collection()
        {
            IAsyncEnumerable<int>? none = null;

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(() => none).IsEmpty());

            Assert.Contains("Expected a collection, but was null", message);
        }

        [Fact]
        public async Task The_function_is_not_called_while_the_chain_is_built()
        {
            var calls = 0;
            var chain = Check.That(() => { calls++; return new Source(1).ReadAsync(); }).HasCountOf(1);
            Assert.Equal(0, calls);

            await chain;
            Assert.Equal(1, calls);
        }

        [Fact]
        public async Task A_function_that_throws_fails_the_chain_in_soft_mode()
        {
            var verify = new SoftAsserter();

            await verify.That(NoStream).IsEmpty();

            Assert.Equal(1, verify.ErrorCount);
        }

        [Fact]
        public async Task A_function_returning_a_type_with_both_interfaces_reads_it_asynchronously()
        {
            var both = new Both();

            await Check.That(() => both).HasCountOf(2);

            Assert.True(both.ReadAsync);
        }

        [Fact]
        public async Task A_sequence_that_throws_fails_the_chain_in_soft_mode()
        {
            var verify = new SoftAsserter();

            await verify.That(() => FailAfterOne()).HasCountOf(1);

            Assert.Equal(1, verify.ErrorCount);
        }

        [Fact]
        public async Task A_type_that_is_both_kinds_starts_the_synchronous_chain()
        {
            var both = new Both();

            await Check.That(both).HasCountOf(2);

            Assert.False(both.ReadAsync);
        }
    }
}
