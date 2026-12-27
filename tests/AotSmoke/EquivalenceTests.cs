using Catchy;
using static Catchy.StatelessAlias;

[assembly: ComparedByMembers(typeof(AotSmoke.Circle))]

namespace AotSmoke
{
    public record Line(string Sku, int Qty);

    public record Order(Guid Id, string Customer, List<Line> Lines, Dictionary<string, decimal> Totals, (int Number, string Code) Ref);

    public abstract record Shape(string Name);

    public sealed record Square(string Name, int Side) : Shape(Name);

    public sealed record Circle(string Name, int Radius) : Shape(Name);

    public record Sketch(Shape Main);

    /// <summary>Deep equality under NativeAOT, on the members the source generator registers.</summary>
    public class EquivalenceTests
    {
        private static readonly Guid Id = Guid.Parse("6f1c1a52-6d1e-4c63-9a53-2f4f3cbe1a10");

        private static Order Sample(int qty) => new(Id, "Ann", [new("A", 1), new("B", qty)],
            new() { ["net"] = 10m }, (7, "x"));

        private static async Task<string> FailureOf(Func<Task> assertion)
        {
            try { await assertion(); }
            catch (AssertionException e) { return e.Message; }
            throw new InvalidOperationException("The assertion did not fail");
        }

        [Test]
        public async Task Equal_records_pass()
            => await Check.That(Sample(2)).IsEquivalentTo(Sample(2));

        [Test]
        public async Task A_nested_difference_is_reported_with_its_path()
        {
            var message = await FailureOf(async () => await Check.That(Sample(2)).IsEquivalentTo(Sample(3)));
            await Check.That(message).Contains("Lines[1].Qty: 2 != 3");
        }

        [Test]
        public async Task An_anonymous_expectation_compares_by_name()
        {
            await Check.That(Sample(2)).IsEquivalentTo(new
            {
                Id,
                Customer = "Ann",
                Lines = new[] { new { Sku = "A", Qty = 1 }, new { Sku = "B", Qty = 2 } },
                Totals = new Dictionary<string, decimal> { ["net"] = 10m },
                Ref = (7, "x"),
            });
        }

        [Test]
        public async Task An_anonymous_projection_of_the_items_compares()
        {
            var order = Sample(2);
            await Check.That(new { Skus = order.Lines.Select(l => new { l.Sku }), First = order.Lines.Take(1).Select(l => new { l.Qty }).ToList() })
                .IsEquivalentTo(new { Skus = new[] { new { Sku = "A" }, new { Sku = "B" } }, First = new[] { new { Qty = 1 } } });
        }

        [Test]
        public async Task A_failure_message_shows_the_members()
        {
            var message = await FailureOf(async () => await Check.That(new Line("A", 1)).IsEquivalentTo(new Line("A", 2)));
            await Check.That(message).Contains("Line { Sku = \"A\", Qty = 1 }");
        }

        [Test]
        public async Task A_collection_contains_an_equivalent_item()
            => await Check.That(Sample(2).Lines).ContainsEquivalentOf(new Line("B", 2));

        [Test]
        public async Task A_subtype_named_by_the_assembly_attribute_is_compared()
        {
            var message = await FailureOf(async () =>
                await Check.That(new Sketch(new Circle("c", 1))).IsEquivalentTo(new Sketch(new Circle("c", 2))));
            await Check.That(message).Contains("Main.Radius: 1 != 2");
        }

        [Test]
        public async Task A_subtype_no_call_site_names_fails_with_the_remedy()
        {
            var message = await FailureOf(async () =>
                await Check.That(new Sketch(new Square("s", 1))).IsEquivalentTo(new Sketch(new Square("s", 1))));
            await Check.That(message).Contains("[assembly: ComparedByMembers(typeof(Square))]");
        }
    }
}
