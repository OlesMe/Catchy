using Catchy;
using static Catchy.StatelessAlias;

namespace AotSmoke
{
    /// <summary>Everyday assertions under NativeAOT.</summary>
    public class CoreTests
    {
        [Test]
        public async Task Values_strings_and_collections()
        {
            await Check.That(42).IsGreaterThan(41).And().IsLessThan(43);
            await Check.That("Catchy").StartsWith("Cat").And().HasLength(6);
            await Check.That(new[] { 1, 2, 3 }).HasCountOf(3).And().Contains(2);
        }

        [Test]
        public async Task Exceptions()
            => await Check.That(async () => { await Task.Yield(); throw new InvalidOperationException("boom"); })
                .Throws<InvalidOperationException>();

        [Test]
        public async Task Soft_failures_are_collected()
        {
            var soft = new SoftAsserter();
            await soft.That(1).Is(2);
            await soft.That("a").Is("b");
            await Check.That(soft.ErrorCount).Is(2);
        }

        [Test]
        public async Task Polling_within_a_timeout()
        {
            var calls = 0;
            await Check.That(async () => { await Task.Yield(); if (++calls < 3) throw new InvalidOperationException("not yet"); })
                .DoesNotThrow()
                .Within(TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(10));
        }
    }
}
