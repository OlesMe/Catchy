using System.Diagnostics;
using System.Runtime.CompilerServices;
using Catchy.Sdk;

namespace Catchy
{
    public static partial class AsserterExtensions
    {
        /// <summary>Starts assertions for a <see cref="DateOnly"/> value.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<DateOnly> That(this Asserter a, DateOnly value,
            [CallerArgumentExpression(nameof(a))] string? aExpr = null,
            [CallerArgumentExpression(nameof(value))] string? vExpr = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0,
            [CallerMemberName] string? member = null)
            => new(a.NewPipeline(asserterExpr: aExpr, methodName: "That", valueExpr: vExpr, file: file, line: line, member: member), value);

        /// <summary>Starts assertions for a nullable <see cref="DateOnly"/> value.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<DateOnly?> That(this Asserter a, DateOnly? value,
            [CallerArgumentExpression(nameof(a))] string? aExpr = null,
            [CallerArgumentExpression(nameof(value))] string? vExpr = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0,
            [CallerMemberName] string? member = null)
            => new(a.NewPipeline(asserterExpr: aExpr, methodName: "That", valueExpr: vExpr, file: file, line: line, member: member), value);

        /// <summary>Starts assertions for a <see cref="TimeOnly"/> value.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<TimeOnly> That(this Asserter a, TimeOnly value,
            [CallerArgumentExpression(nameof(a))] string? aExpr = null,
            [CallerArgumentExpression(nameof(value))] string? vExpr = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0,
            [CallerMemberName] string? member = null)
            => new(a.NewPipeline(asserterExpr: aExpr, methodName: "That", valueExpr: vExpr, file: file, line: line, member: member), value);

        /// <summary>Starts assertions for a nullable <see cref="TimeOnly"/> value.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<TimeOnly?> That(this Asserter a, TimeOnly? value,
            [CallerArgumentExpression(nameof(a))] string? aExpr = null,
            [CallerArgumentExpression(nameof(value))] string? vExpr = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0,
            [CallerMemberName] string? member = null)
            => new(a.NewPipeline(asserterExpr: aExpr, methodName: "That", valueExpr: vExpr, file: file, line: line, member: member), value);
    }

    /// <summary>Provides component projections for <see cref="DateOnly"/> assertion chains.</summary>
    public static class DateOnlyAssertExtensions
    {
        /// <summary>Projects the year component.</summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<int> Year(this ValueAssertions<DateOnly> a)
        { a.Link("Year"); return new(a.GetPipeline(), a.GetValue().Year); }

        /// <summary>Projects the month component.</summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<int> Month(this ValueAssertions<DateOnly> a)
        { a.Link("Month"); return new(a.GetPipeline(), a.GetValue().Month); }

        /// <summary>Projects the day component.</summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<int> Day(this ValueAssertions<DateOnly> a)
        { a.Link("Day"); return new(a.GetPipeline(), a.GetValue().Day); }

        /// <summary>Projects the day number component.</summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<int> DayNumber(this ValueAssertions<DateOnly> a)
        { a.Link("DayNumber"); return new(a.GetPipeline(), a.GetValue().DayNumber); }

        /// <summary>Projects the day-of-week component.</summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<DayOfWeek> DayOfWeek(this ValueAssertions<DateOnly> a)
        { a.Link("DayOfWeek"); return new(a.GetPipeline(), a.GetValue().DayOfWeek); }
    }

    /// <summary>Provides component projections for <see cref="TimeOnly"/> assertion chains.</summary>
    public static class TimeOnlyAssertExtensions
    {
        /// <summary>Projects the hour component.</summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<int> Hour(this ValueAssertions<TimeOnly> a)
        { a.Link("Hour"); return new(a.GetPipeline(), a.GetValue().Hour); }

        /// <summary>Projects the minute component.</summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<int> Minute(this ValueAssertions<TimeOnly> a)
        { a.Link("Minute"); return new(a.GetPipeline(), a.GetValue().Minute); }

        /// <summary>Projects the second component.</summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<int> Second(this ValueAssertions<TimeOnly> a)
        { a.Link("Second"); return new(a.GetPipeline(), a.GetValue().Second); }

        /// <summary>Projects the millisecond component.</summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<int> Millisecond(this ValueAssertions<TimeOnly> a)
        { a.Link("Millisecond"); return new(a.GetPipeline(), a.GetValue().Millisecond); }
    }
}
