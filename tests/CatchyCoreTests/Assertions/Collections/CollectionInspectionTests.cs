using Catchy;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyCoreTests.Assertions.Collections
{
    /// <summary>ContainsEquivalentOf, and items checked one by one by inspectors, in order or in any order.</summary>
    public class CollectionInspectionTests
    {
        public record Item(int Id, string Name);

        private static readonly Item[] Items = [new(1, "a"), new(2, "b"), new(3, "c")];

        [Fact]
        public async Task ContainsEquivalentOf_reads_trailing_options()
        {
            await Check.That(Items).ContainsEquivalentOf(new Item(9, "b"))
                .With((EqualsOptions o) => o.ExcludedProperties.Add("Id"));
        }

        [Fact]
        public async Task ContainsEquivalentOf_shows_the_closest_item()
        {
            var msg = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(Items).ContainsEquivalentOf(new Item(2, "x")));
            AssertionFailureAsserts.ContainsAll(msg, "closest is [1]", "Name: \"b\" != \"x\"");
        }

        [Fact]
        public async Task SatisfyRespectively_runs_awaited_assertions()
        {
            await Check.That(Items).SatisfyRespectively(
                async x => await Check.That(x.Name).Is("a"),
                async x => await Check.That(x.Name).Is("b"),
                async x => await Check.That(x.Id).Is(3));

            var msg = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(Items).SatisfyRespectively(
                    async x => await Check.That(x.Name).Is("a"),
                    async x => await Check.That(x.Name).Is("z"),
                    async x => await Check.That(x.Id).Is(3)));
            AssertionFailureAsserts.ContainsAll(msg, "1 did not", "[1]", "\"z\"");
        }

        [Fact]
        public async Task SatisfyRespectively_wants_one_item_per_inspector()
        {
            var msg = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(Items).SatisfyRespectively(x => Assert.Equal(1, x.Id)));
            AssertionFailureAsserts.ContainsAll(msg, "Expected 1 item(s), one per inspector, but had 3");
        }

        [Fact]
        public async Task SatisfyInAnyOrder_pairs_items_with_inspectors()
        {
            await Check.That(Items).SatisfyInAnyOrder(
                async x => await Check.That(x.Name).Is("c"),
                async x => await Check.That(x.Name).Is("a"),
                async x => await Check.That(x.Name).Is("b"));
        }

        [Fact]
        public async Task SatisfyInAnyOrder_finds_a_pairing_a_first_fit_would_miss()
        {
            // The first inspector fits items 0 and 1; only item 0 fits the second one.
            await Check.That(Items).SatisfyInAnyOrder(
                x => Assert.True(x.Id < 3),
                x => Assert.Equal(1, x.Id),
                x => Assert.Equal(3, x.Id));
        }

        [Fact]
        public async Task SatisfyInAnyOrder_names_an_inspector_no_item_satisfies()
        {
            var msg = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(Items).SatisfyInAnyOrder(
                    async x => await Check.That(x.Name).Is("a"),
                    async x => await Check.That(x.Name).Is("z"),
                    async x => await Check.That(x.Name).Is("c")));
            AssertionFailureAsserts.ContainsAll(msg, "inspector [1] is satisfied by no item", "[0]", "[2]", "\"z\"");
        }

        [Fact]
        public async Task SatisfyInAnyOrder_names_an_inspector_whose_items_are_taken()
        {
            var msg = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(Items).SatisfyInAnyOrder(
                    x => Assert.Equal(1, x.Id),
                    x => Assert.Equal(1, x.Id),
                    x => Assert.Equal(3, x.Id)));
            AssertionFailureAsserts.ContainsAll(msg, "inspector [1] is satisfied only by item(s) [0], each needed by another inspector");
        }
    }
}
