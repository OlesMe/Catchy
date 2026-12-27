using Catchy;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyCoreTests.Assertions.Conditions
{
    /// <summary>Holds(() => condition): the condition is evaluated part by part and a failure shows each part's value.</summary>
    public class ConditionAssertionsTests
    {
        private sealed class Line
        {
            public int Qty { get; set; }
        }

        private sealed class Order
        {
            public int Total { get; set; }
            public List<Line> Lines { get; } = [];
            public string? Note { get; }
        }

        private enum Status { Open, Shipped }

        private readonly record struct Money(decimal Amount)
        {
            public static Money operator +(Money a, Money b) => new(a.Amount + b.Amount);
        }

        private int _calls;

        private int Next() => ++_calls;

        private bool Track(bool value)
        {
            _calls++;
            return value;
        }

        [Fact]
        public async Task A_true_condition_passes()
        {
            var order = new Order { Total = 12 };
            var expected = new Order { Total = 6 };

            await Check.Holds(() => order.Total == expected.Total * 2);
        }

        [Fact]
        public async Task A_false_condition_shows_each_part()
        {
            var order = new Order { Total = 10 };
            var expected = new Order { Total = 6 };

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.Holds(() => order.Total == expected.Total * 2));

            AssertionFailureAsserts.ContainsAll(message,
                "Expected order.Total == expected.Total * 2 to be true, but it was false",
                "\n  order.Total        = 10",
                "\n  expected.Total     = 6",
                "\n  expected.Total * 2 = 12");
        }

        [Fact]
        public async Task Each_part_is_evaluated_once()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.Holds(() => Next() == Next()));

            await Check.That(_calls).Is(2);
            AssertionFailureAsserts.ContainsAll(message, "Next() = 1", "Next() = 2");
        }

        [Fact]
        public async Task Short_circuit_operators_skip_what_csharp_skips()
        {
            await Check.Holds(() => Track(true) || Track(false));
            await Check.Holds(() => !(Track(false) && Track(true)));
            await Check.Holds(() => (Track(true) ? 1 : Next()) == 1);
            string? note = "set";
            await Check.Holds(() => (note ?? Next().ToString(System.Globalization.CultureInfo.InvariantCulture)) == "set");

            await Check.That(_calls).Is(3);
        }

        [Fact]
        public async Task A_part_that_throws_is_named()
        {
            var order = new Order();

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.Holds(() => order.Lines[3].Qty == 1));

            AssertionFailureAsserts.ContainsAll(message,
                "but order.Lines[3] threw ArgumentOutOfRangeException",
                "order.Lines = []");
        }

        [Fact]
        public async Task A_member_of_null_throws_a_null_reference()
        {
            var order = new Order();

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.Holds(() => order.Note!.Length == 3));

            AssertionFailureAsserts.ContainsAll(message, "threw NullReferenceException: order.Note is null");
        }

        [Fact]
        public async Task Nullable_operators_are_lifted()
        {
            int? none = null;
            int? two = 2;
            bool? unknown = null;

            await Check.Holds(() => none == null && two != null);
            await Check.Holds(() => !(none > 1) && !(none < 1));
            await Check.Holds(() => none + 1 == null && two + 1 == 3);
            await Check.Holds(() => (unknown & false) == false && (unknown | true) == true && (unknown & true) == null);
        }

        [Fact]
        public async Task Conversions_follow_csharp_casts()
        {
            var ratio = 2.7;
            var big = 300;
            var status = Status.Shipped;
            object boxed = 5;

            await Check.Holds(() => (int)ratio == 2 && (int)-ratio == -2);
            await Check.Holds(() => unchecked((byte)big) == 44);
            await Check.Holds(() => (Status)1 == status && (int)status == 1);
            await Check.Holds(() => (int)boxed == 5 && boxed is int && boxed as string == null);
            await Check.Holds(() => (long)big * 10_000_000_000 == 3_000_000_000_000);

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.Holds(() => checked((byte)big) == 44));
            AssertionFailureAsserts.ContainsAll(message, "threw OverflowException");
        }

        [Fact]
        public async Task Operators_follow_csharp()
        {
            int a = 7, b = 2;
            uint u = 7;
            long l = -8;
            ulong ul = 1;
            double nan = double.NaN, otherNan = double.NaN;
            var name = "Ada";

            await Check.Holds(() => a / b == 3 && a % b == 1 && (a & b) == 2 && (a | b) == 7 && (a ^ b) == 5);
            await Check.Holds(() => a << 2 == 28 && l >> 1 == -4 && ~a == -8 && -a == -7);
            await Check.Holds(() => u - 8 == uint.MaxValue && ul << 63 == 9223372036854775808UL);
            await Check.Holds(() => nan != otherNan && !(nan == otherNan) && 0.1 + 0.2 > 0.3);
            await Check.Holds(() => name + "!" == "Ada!" && name.Length == 3);
            await Check.Holds(() => new Money(1.5m) + new Money(2m) == new Money(3.5m) && 1.1m * 2 == 2.2m);
        }

        [Fact]
        public async Task Arrays_lists_initializers_and_lambdas_are_evaluated()
        {
            var numbers = new[] { 1, 2, 3 };
            var order = new Order();
            order.Lines.Add(new Line { Qty = 2 });

            await Check.Holds(() => numbers[1] == 2 && numbers.Length == 3);
            await Check.Holds(() => numbers.Contains(3) && !numbers.Contains(4));
            await Check.Holds(() => new[] { 1, 2 }.Contains(2) && new int[2].Length == 2);
            await Check.Holds(() => new List<int> { 1, 2 }.Count == 2 && new Line { Qty = 4 }.Qty == 4);
            await Check.Holds(() => order.Lines.Any(x => x.Qty == 2) && order.Lines.Sum(x => x.Qty) == 2);
        }

        [Fact]
        public async Task Within_evaluates_the_condition_again()
        {
            await Check.Holds(() => Next() >= 3).Within(TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(5));

            await Check.That(_calls).Is(3);
        }

        [Fact]
        public async Task WithRetry_reports_the_last_attempt()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.Holds(() => Next() > 10).WithRetry(3, TimeSpan.FromMilliseconds(1)));

            // The first attempt and three more.
            await Check.That(_calls).Is(4);
            AssertionFailureAsserts.ContainsAll(message, "Next() = 4");
        }

        [Fact]
        public async Task Because_and_soft_mode_apply()
        {
            var total = 1;

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.Holds(() => total == 2).Because("two items were added"));
            AssertionFailureAsserts.ContainsAll(message, "two items were added", "total = 1");

            var soft = Asserter.NewSoft();
            await soft.Holds(() => total == 2);
            await soft.Holds(() => total == 1);
            await Check.That(soft.ErrorCount).Is(1);
        }
    }
}
