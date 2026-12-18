using System.Diagnostics;
using System.Runtime.CompilerServices;
using Catchy.Sdk;

namespace Catchy
{
    public static class DateTimeKindAssertExtensions
    {
        /// <summary>Asserts that the value has the given <see cref="DateTimeKind"/>.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<DateTime?> HasKind(this ValueAssertions<DateTime?> a, DateTimeKind kind,
            [CallerArgumentExpression(nameof(kind))] string? expr = null)
        {
            a.Link("HasKind", expr);
            a.Op(x => CheckOperation.Sync(
                () => x.GetValue() is { } v && v.Kind == kind,
                () => x.GetValue() is { } v ? $"Expected kind {kind}, but was {v.Kind}" : "Expected a value, but was null",
                x.IsSkipped(), expected: kind));
            return a;
        }
    }

    public static class TimeSpanComparisonAssertExtensions
    {
        /// <summary>Asserts that the duration is longer than <paramref name="other"/>.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<TimeSpan> IsLongerThan(this ValueAssertions<TimeSpan> a, TimeSpan other,
            [CallerArgumentExpression(nameof(other))] string? expr = null)
        { a.Link("IsLongerThan", expr); a.Op(x => TimeSpanChecks.GreaterThan(x.GetValue(), other, x.IsSkipped())); return a; }

        /// <summary>Asserts that the duration is shorter than <paramref name="other"/>.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<TimeSpan> IsShorterThan(this ValueAssertions<TimeSpan> a, TimeSpan other,
            [CallerArgumentExpression(nameof(other))] string? expr = null)
        { a.Link("IsShorterThan", expr); a.Op(x => TimeSpanChecks.LessThan(x.GetValue(), other, x.IsSkipped())); return a; }

        /// <summary>Asserts that the duration is within <paramref name="within"/> of <paramref name="expected"/>.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<TimeSpan> IsCloseTo(this ValueAssertions<TimeSpan> a, TimeSpan expected, TimeSpan within,
            [CallerArgumentExpression(nameof(expected))] string? expr = null,
            [CallerArgumentExpression(nameof(within))] string? withinExpr = null)
        { a.Link("IsCloseTo", expr, withinExpr); a.Op(x => TimeSpanChecks.IsCloseTo(x.GetValue(), expected, within, x.IsSkipped())); return a; }
    }

}
