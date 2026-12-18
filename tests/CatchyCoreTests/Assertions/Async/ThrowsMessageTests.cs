using Catchy;
using CatchyCoreTests.Helpers;
using static Catchy.StatelessAlias;

namespace CatchyCoreTests.Assertions.Async
{
    // What a failed Throws says: no exception, another exception type, or the right type whose condition did not hold.
    public class ThrowsMessageTests
    {
        [Fact]
        public async Task A_condition_that_does_not_hold_is_named_with_what_was_thrown()
        {
            var msg = await Catch.FailureOf(async ()
                => await Check.That(() => throw new InvalidOperationException("quota exceeded"))
                    .Throws<InvalidOperationException>(e => e.Message.Contains("invalid")));

            Assert.Contains("Expected func to throw InvalidOperationException matching the condition, but threw InvalidOperationException: \"quota exceeded\"", msg);
        }

        [Fact]
        public async Task Another_exception_type_is_named_as_before()
        {
            var msg = await Catch.FailureOf(async ()
                => await Check.That(() => throw new ArgumentException("bad id"))
                    .Throws<InvalidOperationException>(e => true));

            Assert.Contains("Expected func to throw InvalidOperationException, but threw ArgumentException", msg);
            Assert.DoesNotContain("matching the condition", msg);
        }

        [Fact]
        public async Task No_exception_is_reported_as_completed()
        {
            var msg = await Catch.FailureOf(async ()
                => await Check.That(() => Task.CompletedTask).Throws<InvalidOperationException>());

            Assert.Contains("Expected func to throw InvalidOperationException, but completed", msg);
        }

        [Fact]
        public async Task A_task_with_a_condition_that_does_not_hold_says_so_too()
        {
            var task = Task.FromException<int>(new InvalidOperationException("quota exceeded"));
            var msg = await Catch.FailureOf(async ()
                => await Check.That(task).Throws<int, InvalidOperationException>(e => e.Message.Contains("invalid")));

            Assert.Contains("Expected task to throw InvalidOperationException matching the condition, but threw InvalidOperationException: \"quota exceeded\"", msg);
        }
    }
}
