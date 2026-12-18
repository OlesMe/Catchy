using System.Diagnostics;
using System.Runtime.CompilerServices;
using Catchy.Sdk;

namespace Catchy
{
    public static class DateOnlyComparisonAssertExtensions
    {
        /// <summary>Asserts that the date is before <paramref name="other"/>.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<DateOnly> IsBefore(this ValueAssertions<DateOnly> a, DateOnly other,
            [CallerArgumentExpression(nameof(other))] string? expr = null)
        { a.Link("IsBefore", expr); a.Op(x => DateTimeChecks.IsBefore(x.GetValue(), other, x.IsSkipped())); return a; }

        /// <summary>Asserts that the date is after <paramref name="other"/>.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<DateOnly> IsAfter(this ValueAssertions<DateOnly> a, DateOnly other,
            [CallerArgumentExpression(nameof(other))] string? expr = null)
        { a.Link("IsAfter", expr); a.Op(x => DateTimeChecks.IsAfter(x.GetValue(), other, x.IsSkipped())); return a; }

        /// <summary>Asserts the year component.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<DateOnly> HasYear(this ValueAssertions<DateOnly> a, int year,
            [CallerArgumentExpression(nameof(year))] string? expr = null)
        { a.Link("HasYear", expr); a.Op(x => DateTimeChecks.HasYear(x.GetValue(), year, x.IsSkipped())); return a; }

        /// <summary>Asserts the month component.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<DateOnly> HasMonth(this ValueAssertions<DateOnly> a, int month,
            [CallerArgumentExpression(nameof(month))] string? expr = null)
        { a.Link("HasMonth", expr); a.Op(x => DateTimeChecks.HasMonth(x.GetValue(), month, x.IsSkipped())); return a; }

        /// <summary>Asserts the day component.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<DateOnly> HasDay(this ValueAssertions<DateOnly> a, int day,
            [CallerArgumentExpression(nameof(day))] string? expr = null)
        { a.Link("HasDay", expr); a.Op(x => DateTimeChecks.HasDay(x.GetValue(), day, x.IsSkipped())); return a; }

        /// <summary>Asserts that the date is before today.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<DateOnly> IsInThePast(this ValueAssertions<DateOnly> a)
        { a.Link("IsInThePast"); a.Op(x => DateTimeChecks.IsInThePast(x.GetValue(), x.IsSkipped())); return a; }

        /// <summary>Asserts that the date is after today.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<DateOnly> IsInTheFuture(this ValueAssertions<DateOnly> a)
        { a.Link("IsInTheFuture"); a.Op(x => DateTimeChecks.IsInTheFuture(x.GetValue(), x.IsSkipped())); return a; }
    }

    public static class TimeOnlyComparisonAssertExtensions
    {
        /// <summary>Asserts that the time is before <paramref name="other"/>.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<TimeOnly> IsBefore(this ValueAssertions<TimeOnly> a, TimeOnly other,
            [CallerArgumentExpression(nameof(other))] string? expr = null)
        { a.Link("IsBefore", expr); a.Op(x => DateTimeChecks.IsBefore(x.GetValue(), other, x.IsSkipped())); return a; }

        /// <summary>Asserts that the time is after <paramref name="other"/>.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<TimeOnly> IsAfter(this ValueAssertions<TimeOnly> a, TimeOnly other,
            [CallerArgumentExpression(nameof(other))] string? expr = null)
        { a.Link("IsAfter", expr); a.Op(x => DateTimeChecks.IsAfter(x.GetValue(), other, x.IsSkipped())); return a; }

        /// <summary>Asserts the hour component.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<TimeOnly> HasHour(this ValueAssertions<TimeOnly> a, int hour,
            [CallerArgumentExpression(nameof(hour))] string? expr = null)
        { a.Link("HasHour", expr); a.Op(x => DateTimeChecks.HasHour(x.GetValue(), hour, x.IsSkipped())); return a; }

        /// <summary>Asserts the minute component.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<TimeOnly> HasMinute(this ValueAssertions<TimeOnly> a, int minute,
            [CallerArgumentExpression(nameof(minute))] string? expr = null)
        { a.Link("HasMinute", expr); a.Op(x => DateTimeChecks.HasMinute(x.GetValue(), minute, x.IsSkipped())); return a; }

        /// <summary>Asserts the second component.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<TimeOnly> HasSecond(this ValueAssertions<TimeOnly> a, int second,
            [CallerArgumentExpression(nameof(second))] string? expr = null)
        { a.Link("HasSecond", expr); a.Op(x => DateTimeChecks.HasSecond(x.GetValue(), second, x.IsSkipped())); return a; }
    }
}
