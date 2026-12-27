using Catchy;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyCoreTests.Core
{
    /// <summary>
    /// Equivalence compares BCL values (Guid, enums, DateTime, Uri, ...) with Equals and follows key-value pairs and tuples
    /// into their items.
    /// </summary>
    public class EquivalenceValueMemberTests
    {
        public enum TicketStatus { Open, Closed }

        public record Ticket(Guid Id, TicketStatus Status, (int Number, string Code) Ref, DateTime At, Uri Link);

        public record Line(string Sku, int Qty);

        private static readonly DateTime At = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private static Ticket Sample(Guid id) => new(id, TicketStatus.Open, (1, "a"), At, new Uri("https://example.org/1"));

        [Fact]
        public async Task A_different_guid_fails()
        {
            var id = Guid.NewGuid();
            var other = Guid.NewGuid();
            var msg = await TestHelpers.ShouldFailWithMessageAsync(
                async () => await Check.That(Sample(id)).IsEquivalentTo(Sample(other)));
            AssertionFailureAsserts.ContainsAll(msg, $"Id: {id} != {other}");
        }

        [Fact]
        public async Task A_different_enum_value_fails()
        {
            var id = Guid.NewGuid();
            var msg = await TestHelpers.ShouldFailWithMessageAsync(
                async () => await Check.That(Sample(id)).IsEquivalentTo(Sample(id) with { Status = TicketStatus.Closed }));
            AssertionFailureAsserts.ContainsAll(msg, "Status: Open != Closed");
        }

        [Fact]
        public async Task A_tuple_is_compared_item_by_item()
        {
            var id = Guid.NewGuid();
            var msg = await TestHelpers.ShouldFailWithMessageAsync(
                async () => await Check.That(Sample(id)).IsEquivalentTo(Sample(id) with { Ref = (1, "b") }));
            AssertionFailureAsserts.ContainsAll(msg, "Ref.Item2: \"a\" != \"b\"");
        }

        [Fact]
        public async Task Equal_values_pass()
        {
            var id = Guid.NewGuid();
            await Check.That(Sample(id)).IsEquivalentTo(Sample(id));
        }

        [Fact]
        public async Task A_dictionary_value_is_compared_member_by_member()
        {
            var actual = new Dictionary<string, Line> { ["x"] = new("A", 1) };
            var expected = new Dictionary<string, Line> { ["x"] = new("A", 2) };
            var msg = await TestHelpers.ShouldFailWithMessageAsync(
                async () => await Check.That(new { Lines = actual }).IsEquivalentTo(new { Lines = expected }));
            AssertionFailureAsserts.ContainsAll(msg, "Lines[0].Value.Qty: 1 != 2");
        }
    }
}
