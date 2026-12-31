using Catchy;
using static Catchy.StatelessAlias;

namespace AotSmoke
{
    /// <summary>Holds(() => condition) under NativeAOT and C# 14, where array methods bind to spans.</summary>
    public class ConditionTests
    {
        private sealed class Line
        {
            public int Qty { get; set; }
        }

        private static async Task<string> FailureOf(Func<Task> assertion)
        {
            try
            {
                await assertion();
            }
            catch (AssertionException ex)
            {
                return ex.Message;
            }
            throw new InvalidOperationException("Expected the assertion to fail");
        }

        [Test]
        public async Task A_failure_shows_each_part()
        {
            var total = 10;
            var expected = 6;

            var message = await FailureOf(async () => await Check.Holds(() => total == expected * 2));

            await Check.That(message).Contains("  expected * 2 = 12").And().Contains("  total        = 10");
        }

        // An array literal or an object initializer inside the condition makes the compiler-built tree warn under
        // NativeAOT (Expression.NewArrayInit, Expression.Bind): the values are made outside it.
        [Test]
        public async Task Members_calls_constructors_and_lambdas()
        {
            var lines = new List<Line> { new() { Qty = 2 } };
            var ratios = new[] { 1.5, 2.5 };

            await Check.Holds(() => lines[0].Qty == 2 && lines.Count == 1 && ratios.Length == 2 && ratios[1] > 2);
            await Check.Holds(() => lines.Any(l => l.Qty > 1) && new Line().Qty == 0);
            await Check.Holds(() => new List<int>(lines.Select(l => l.Qty)).Count == 1);
        }

        [Test]
        public async Task Contains_over_an_array_binds_to_a_span_and_works()
        {
            var numbers = new[] { 1, 2, 3 };

            await Check.Holds(() => numbers.Contains(2) && !numbers.Contains(5));
        }

        [Test]
        public async Task Other_span_methods_are_refused_with_their_name()
        {
            var numbers = new[] { 1, 2, 3 };
            var same = new[] { 1, 2, 3 };

            var message = await FailureOf(async () => await Check.Holds(() => numbers.SequenceEqual(same)));

            await Check.That(message).Contains("MemoryExtensions.SequenceEqual").And().Contains("span");
        }

        [Test]
        public async Task Returns_binds_the_result_also_in_a_nested_lambda()
        {
            var lines = new List<Line> { new() { Qty = 2 }, new() { Qty = 3 } };
            Func<Task<List<Line>>> fetch = () => Task.FromResult(lines);

            await Check.That(fetch).Returns(r => r.Count == 2 && r.All(l => l.Qty >= r[0].Qty));
            await Check.That(fetch).Returns(r => Check.That(r).HasCountOf(2)).WithRetry(1);
        }

        [Test]
        public async Task Within_evaluates_again()
        {
            var calls = 0;
            Func<bool> ready = () => ++calls >= 3;

            await Check.Holds(() => ready()).Within(TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(5));
        }
    }
}
