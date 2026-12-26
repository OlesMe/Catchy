using Catchy;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyCoreTests.Assertions.Numerics
{
    /// <summary>IsCloseTo / IsApproximately with Tolerance.Relative: the difference as a fraction of the expected value.</summary>
    public class RelativeToleranceTests
    {
        [Fact]
        public async Task A_difference_within_the_fraction_passes()
        {
            await Check.That(101.0).IsCloseTo(100.0, Tolerance.Relative(0.01));
            await Check.That(-99.0).IsCloseTo(-100.0, Tolerance.Relative(0.01));
            await Check.That(1_000_500.0).IsApproximately(1_000_000.0, Tolerance.Relative(0.001));
        }

        [Fact]
        public async Task A_difference_beyond_it_fails_with_the_share()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(103.0).IsCloseTo(100.0, Tolerance.Relative(0.01)));

            AssertionFailureAsserts.ContainsAll(message, "to be within 1% of 100", "difference was 3 (3%)");
        }

        [Fact]
        public async Task Float_decimal_and_nullable_values_take_it_too()
        {
            await Check.That(101f).IsCloseTo(100f, Tolerance.Relative(0.01));
            await Check.That(101m).IsCloseTo(100m, Tolerance.Relative(0.01));
            await Check.That((double?)101.0).IsCloseTo(100.0, Tolerance.Relative(0.01));
            await Check.That((decimal?)101m).IsApproximately(100m, Tolerance.Relative(0.01));

            await TestHelpers.ShouldFailWithMessageAsync(async () => await Check.That(102m).IsCloseTo(100m, Tolerance.Relative(0.01)));
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That((double?)null).IsCloseTo(100.0, Tolerance.Relative(0.01)));
            AssertionFailureAsserts.ContainsAll(message, "Expected a value, but was null");
        }

        [Fact]
        public async Task Against_zero_only_zero_passes()
        {
            await Check.That(0.0).IsCloseTo(0.0, Tolerance.Relative(0.5));
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(0.001).IsCloseTo(0.0, Tolerance.Relative(0.5)));

            AssertionFailureAsserts.ContainsAll(message, "difference was 0.001");
        }

        [Fact]
        public async Task NaN_never_passes()
        {
            await TestHelpers.ShouldFailWithMessageAsync(async () => await Check.That(double.NaN).IsCloseTo(100.0, Tolerance.Relative(0.5)));
        }

        [Fact]
        public void A_negative_or_infinite_fraction_is_rejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Tolerance.Relative(-0.01));
            Assert.Throws<ArgumentOutOfRangeException>(() => Tolerance.Relative(double.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => Tolerance.Relative(double.NaN));
        }

        [Fact]
        public async Task An_absolute_tolerance_is_still_a_number()
        {
            await Check.That(10.05).IsCloseTo(10.0, 0.1);
        }
    }
}
