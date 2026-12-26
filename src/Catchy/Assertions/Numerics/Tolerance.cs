using System.Globalization;

namespace Catchy
{
    /// <summary>
    /// A tolerance for <c>IsCloseTo</c> / <c>IsApproximately</c> other than an absolute difference.
    /// An absolute tolerance is passed as a number: <c>IsCloseTo(100.0, 0.5)</c>.
    /// </summary>
    public readonly struct Tolerance : IEquatable<Tolerance>
    {
        private Tolerance(double fraction) => Fraction = fraction;

        /// <summary>The allowed difference as a fraction of the expected value: 0.01 allows 1%.</summary>
        public double Fraction { get; }

        /// <summary>
        /// A difference of at most <paramref name="fraction"/> of the expected value's magnitude: <c>0.01</c> is 1%.
        /// With an expected value of zero only zero passes.
        /// </summary>
        public static Tolerance Relative(double fraction)
            => fraction >= 0 && !double.IsInfinity(fraction)
                ? new Tolerance(fraction)
                : throw new ArgumentOutOfRangeException(nameof(fraction), fraction, "A relative tolerance is a finite fraction of at least 0.");

        /// <summary>The difference as shown in a failure message: the absolute value and, against a non-zero expected value, the share of it.</summary>
        public static string DescribeDifference(double difference, double expected)
            => expected == 0
                ? difference.ToString("G", CultureInfo.InvariantCulture)
                : $"{difference.ToString("G", CultureInfo.InvariantCulture)} ({Percent(difference / Math.Abs(expected))})";

        /// <summary>The tolerance as a percentage, e.g. <c>1%</c>.</summary>
        public override string ToString() => Percent(Fraction);

        public bool Equals(Tolerance other) => Fraction.Equals(other.Fraction);
        public override bool Equals(object? obj) => obj is Tolerance other && Equals(other);
        public override int GetHashCode() => Fraction.GetHashCode();
        public static bool operator ==(Tolerance left, Tolerance right) => left.Equals(right);
        public static bool operator !=(Tolerance left, Tolerance right) => !left.Equals(right);

        private static string Percent(double fraction) => (fraction * 100).ToString("0.####", CultureInfo.InvariantCulture) + "%";
    }
}
