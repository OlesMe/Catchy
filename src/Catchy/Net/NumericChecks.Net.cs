using System.Numerics;

namespace Catchy.Sdk
{
    public static partial class NumericChecks
    {
        public static CheckOperation IsEven(Int128 actual, bool isSkipped)
            => CheckOperation.Sync(() => actual % 2 == 0, () => $"Expected {actual} to be even", isSkipped);

        public static CheckOperation IsOdd(Int128 actual, bool isSkipped)
            => CheckOperation.Sync(() => actual % 2 != 0, () => $"Expected {actual} to be odd", isSkipped);

        public static CheckOperation IsMultipleOf(Int128 actual, Int128 divisor, bool isSkipped, string? divisorExpr = null)
            => CheckOperation.Sync(
                () => divisor != 0 && actual % divisor == 0,
                () => $"Expected {actual} to be a multiple of {Fmt(divisor, divisorExpr)}",
                isSkipped);

        public static CheckOperation IsEven(Int128? actual, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is { } v && v % 2 == 0,
                () => actual is null ? "Expected a value, but was null" : $"Expected {actual} to be even",
                isSkipped);

        public static CheckOperation IsOdd(Int128? actual, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is { } v && v % 2 != 0,
                () => actual is null ? "Expected a value, but was null" : $"Expected {actual} to be odd",
                isSkipped);

        public static CheckOperation IsMultipleOf(Int128? actual, Int128 divisor, bool isSkipped, string? divisorExpr = null)
            => CheckOperation.Sync(
                () => actual is { } v && divisor != 0 && v % divisor == 0,
                () => actual is null ? "Expected a value, but was null" : $"Expected {actual} to be a multiple of {Fmt(divisor, divisorExpr)}",
                isSkipped);

        public static CheckOperation IsEven(UInt128 actual, bool isSkipped)
            => CheckOperation.Sync(() => actual % 2 == 0, () => $"Expected {actual} to be even", isSkipped);

        public static CheckOperation IsOdd(UInt128 actual, bool isSkipped)
            => CheckOperation.Sync(() => actual % 2 != 0, () => $"Expected {actual} to be odd", isSkipped);
    }
}
