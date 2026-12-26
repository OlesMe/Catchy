using Catchy;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyCoreTests.Assertions.Objects
{
    /// <summary>Equivalence options set after the check, with a trailing With(...), apply to it.</summary>
    public class TrailingEquivalenceOptionsTests
    {
        public record Item(int Id, string Name);

        [Fact]
        public async Task IsEquivalentTo_reads_trailing_options()
        {
            await Check.That((object)new Item(1, "a")).IsEquivalentTo(new Item(2, "a"))
                .With((EqualsOptions o) => o.ExcludedProperties.Add("Id"));
        }

        [Fact]
        public async Task IsNotEquivalentTo_reads_trailing_options()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That((object)new Item(1, "a")).IsNotEquivalentTo(new Item(2, "a"))
                    .With((EqualsOptions o) => o.ExcludedProperties.Add("Id")));

            AssertionFailureAsserts.ContainsAll(message, "not to be equivalent");
        }

    }
}
