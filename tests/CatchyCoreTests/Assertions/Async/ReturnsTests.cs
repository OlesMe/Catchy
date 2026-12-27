using Catchy;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyCoreTests.Assertions.Async
{
    /// <summary>Returns: a check on a function's result, which a polled, retried or held chain makes on every new result.</summary>
    public class ReturnsTests
    {
        public sealed record Order(string Status, List<int> Lines, int Min = 0);

        private static readonly TimeSpan Every = TimeSpan.FromMilliseconds(10);

        // Returns the given orders one per call, then the last one again.
        private sealed class Repository(params Order[] orders)
        {
            public int Calls { get; private set; }

            public async Task<Order> GetAsync()
            {
                await Task.Yield();
                return orders[Math.Min(Calls++, orders.Length - 1)];
            }
        }

        private static Order Open => new("Open", [1, 2]);
        private static Order Shipped => new("Shipped", [1, 2, 3]);

        [Fact]
        public async Task A_condition_on_the_result_passes()
        {
            var repo = new Repository(Shipped);

            await Check.That(repo.GetAsync).Returns(o => o.Status == "Shipped" && o.Lines.Count == 3);
        }

        [Fact]
        public async Task A_false_condition_shows_its_parts_with_the_result()
        {
            var repo = new Repository(Open);

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(repo.GetAsync).Returns(o => o.Status == "Shipped"));

            AssertionFailureAsserts.ContainsAll(message,
                "Expected o.Status == \"Shipped\" to be true, but it was false",
                "  o        = Order { Status = \"Open\"",
                "  o.Status = \"Open\"");
        }

        [Fact]
        public async Task Within_calls_the_function_again_until_the_result_passes()
        {
            var repo = new Repository(Open, Open, Shipped);

            await Check.That(repo.GetAsync).Returns(o => o.Status == "Shipped").Within(TimeSpan.FromSeconds(5), Every);

            await Check.That(repo.Calls).Is(3);
        }

        [Fact]
        public async Task A_result_that_never_passes_fails_with_the_attempts_and_the_last_result()
        {
            var repo = new Repository(Open);

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(repo.GetAsync).Returns(o => o.Status == "Shipped").WithRetry(2, Every));

            AssertionFailureAsserts.ContainsAll(message, "Failed 3 attempts in ", " ms, the last one:", "o.Status = \"Open\"");
        }

        [Fact]
        public async Task A_nested_lambda_can_use_the_result()
            => await Check.That(new Repository(new Order("Open", [5, 7], Min: 4)).GetAsync).Returns(o => o.Lines.All(l => l > o.Min));

        [Fact]
        public async Task A_chain_on_the_result_runs_on_every_attempt()
        {
            var repo = new Repository(Open, Shipped);

            await Check.That(repo.GetAsync).Returns(o => Check.That(o.Lines).HasCountOf(3)).Within(TimeSpan.FromSeconds(5), Every);

            await Check.That(repo.Calls).Is(2);
        }

        [Fact]
        public async Task A_failing_chain_on_the_result_shows_its_failure_and_the_result()
        {
            var repo = new Repository(Open);

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(repo.GetAsync).Returns(o => Check.That(o.Lines).HasCountOf(3)));

            AssertionFailureAsserts.ContainsAll(message,
                "Expected the result to pass Check.That(o.Lines).HasCountOf(3), but:",
                "  o = Order { Status = \"Open\"");
        }

        [Fact]
        public async Task A_soft_chain_inside_collects_nothing_and_hooks_see_only_the_outer_outcome()
        {
            var inner = new SoftAsserter();
            var innerResults = 0;
            var outerResults = new List<AssertionStatus>();
            var observed = Asserter.NewStateful(s => s.OnAssertion = [_ => { innerResults++; return default; }]);
            var outer = Asserter.NewStateful(s => s.OnAssertion = [i => { outerResults.Add(i.Status); return default; }]);
            var repo = new Repository(Open, Open, Shipped);

            await outer.That(repo.GetAsync).Returns(o => inner.That(o.Status).Is("Shipped")).Within(TimeSpan.FromSeconds(5), Every);
            await outer.That(repo.GetAsync).Returns(o => observed.That(o.Status).Is("Shipped"));

            await Check.That(inner.ErrorCount).Is(0);
            await Check.That(innerResults).Is(0);
            await Check.That(outerResults).IsSequenceEqualTo([AssertionStatus.Passed, AssertionStatus.Passed]);
        }

        [Fact]
        public async Task A_function_that_throws_is_named_in_the_failure()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(async () => { await Task.Yield(); return Fail(); }).Returns(o => o.Status == "Shipped"));

            await Check.That(message).Contains("Expected func to return a result, but it threw InvalidOperationException: not found");
        }

        private static Order Fail() => throw new InvalidOperationException("not found");

        [Fact]
        public async Task A_chain_inside_cannot_be_polled_itself()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(new Repository(Open).GetAsync)
                    .Returns(o => Check.That(async () => await Task.FromResult(o)).Succeeds().Within(TimeSpan.FromSeconds(1))));

            AssertionFailureAsserts.ContainsAll(message, "InvalidOperationException", "put Within, WithRetry or During on the outer chain");
        }

        [Fact]
        public async Task A_result_can_be_held_for_a_while()
        {
            var repo = new Repository(Shipped, Shipped, Open);

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(repo.GetAsync).Returns(o => o.Status == "Shipped").During(TimeSpan.FromSeconds(5), Every));

            AssertionFailureAsserts.ContainsAll(message, "then attempt 3 failed:", "o.Status = \"Open\"");
        }
    }
}
