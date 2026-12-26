using System.Globalization;
using Catchy;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyCoreTests.Core
{
    /// <summary>
    /// Failure messages: paths into object graphs, values shown by their members, what a collection held and what it
    /// missed, line endings in string differences, and the same text on every culture.
    /// </summary>
    public class FailureMessageTests
    {
        public record Line(string Sku, int Qty);
        public record Order(int Id, string Customer, List<Line> Lines, DateTime At);

        private static Order Sample(string customer, params Line[] lines)
            => new(1, customer, [.. lines], new DateTime(2026, 1, 2, 3, 4, 5));

        [Fact]
        public async Task Equivalence_names_the_path_into_a_nested_collection()
        {
            var actual = Sample("Ann", new Line("A", 1), new Line("B", 2), new Line("C", 3));
            var expected = Sample("Anne", new Line("A", 1), new Line("B", 5), new Line("D", 3));

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That<Order>(actual).IsEquivalentTo(expected));

            AssertionFailureAsserts.ContainsAll(message,
                "  Customer: \"Ann\" != \"Anne\"",
                "  Lines[1].Qty: 2 != 5",
                "  Lines[2].Sku: \"C\" != \"D\"");
            Assert.DoesNotContain("  Lines: ", message);
        }

        [Fact]
        public async Task Equivalence_reports_items_missing_and_extra_in_a_nested_collection()
        {
            var actual = Sample("Ann", new Line("A", 1), new Line("B", 2));
            var expected = Sample("Ann", new Line("A", 1), new Line("B", 2), new Line("C", 3));

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That<Order>(actual).IsEquivalentTo(expected));

            Assert.Contains("  Lines[2]: missing, expected Line { Sku = \"C\", Qty = 3 }", message);
        }

        [Fact]
        public async Task Equivalence_ignoring_order_reports_missing_and_extra_items()
        {
            var actual = Sample("Ann", new Line("B", 2), new Line("A", 1), new Line("X", 9));
            var expected = Sample("Ann", new Line("A", 1), new Line("B", 2), new Line("C", 3));

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That<Order>(actual).IsEquivalentTo(expected).With(o => o.IgnoreCollectionOrder = true));

            AssertionFailureAsserts.ContainsAll(message,
                "  Lines: missing [Line { Sku = \"C\", Qty = 3 }]",
                "  Lines: extra [Line { Sku = \"X\", Qty = 9 }]");
        }

        [Fact]
        public async Task A_record_is_shown_by_its_members_not_by_its_ToString()
        {
            var actual = Sample("Ann", new Line("A", 1));
            var expected = Sample("Anne", new Line("A", 1));

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That<Order>(actual).IsEquivalentTo(expected));

            Assert.Contains("Order { Id = 1, Customer = \"Ann\", Lines = [Line { … }], At = 2026-01-02 03:04:05 }", message);
            Assert.DoesNotContain("List`1", message);
        }

        [Fact]
        public async Task An_anonymous_object_is_shown_by_its_members()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That<object>(new { A = 1.5, B = "x" }).IsEquivalentTo(new { A = 2.5, B = "x" }));

            AssertionFailureAsserts.ContainsAll(message, "Expected new { A = 1.5, B = \"x\" } to be equivalent to", "  A: 1.5 != 2.5");
        }

        [Fact]
        public async Task Collection_equivalence_shows_the_actual_items_and_what_is_missing_and_extra()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(new List<int> { 1, 2, 3, 4 }).IsEquivalentTo(new List<int> { 1, 2, 5, 4 }));

            AssertionFailureAsserts.ContainsAll(message,
                "Expected collection to be equivalent to [1, 2, 5, 4], but was [1, 2, 3, 4]",
                "  missing: [5]",
                "  extra:   [3]");
        }

        [Fact]
        public async Task Sequence_equality_shows_the_actual_items_and_the_first_difference()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(new List<int> { 1, 2, 3 }).IsSequenceEqualTo(new List<int> { 1, 9, 3 }));

            AssertionFailureAsserts.ContainsAll(message,
                "Expected collection to equal [1, 9, 3] (same order), but was [1, 2, 3]",
                "  first difference at [1]: 2 != 9");
        }

        [Fact]
        public async Task String_difference_shows_a_carriage_return_apart_from_a_line_feed()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That("line one\r\nline two").Is("line one\nline two"));

            AssertionFailureAsserts.ContainsAll(message,
                "  expected: line one⏎line two",
                "  actual:   line one␍⏎line two");
        }

        [Fact]
        public async Task String_difference_caret_points_at_the_first_difference_when_the_context_is_cut()
        {
            var expected = new string('a', 40) + "X" + new string('a', 40);
            var actual = new string('a', 40) + "Y" + new string('a', 40);

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(actual).Is(expected));

            var lines = message.Replace("\r\n", "\n").Split('\n');
            var expectedLine = lines.Single(l => l.StartsWith("  expected: ", StringComparison.Ordinal));
            var caretLine = lines.Single(l => l.TrimEnd() is { Length: > 0 } t && t.Trim() == "^");
            Assert.Equal('X', expectedLine[caretLine.IndexOf('^')]);
        }

        [Fact]
        public async Task Messages_read_the_same_on_every_culture()
        {
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo("uk-UA");
            try
            {
                var close = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                    await Check.That(1.25).IsCloseTo(1.5, 0.01));
                Assert.Contains("Expected 1.25 to be within 0.01 of 1.5, but difference was 0.25", close);

                var record = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                    await Check.That<object>(new { Price = 1.5m, At = new DateTime(2026, 1, 2) })
                        .IsEquivalentTo(new { Price = 2.5m, At = new DateTime(2026, 1, 2) }));
                AssertionFailureAsserts.ContainsAll(record, "new { Price = 1.5, At = 2026-01-02 00:00:00 }", "  Price: 1.5 != 2.5");
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        }
    }
}
