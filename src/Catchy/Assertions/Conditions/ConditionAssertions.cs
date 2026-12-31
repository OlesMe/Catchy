using System.Diagnostics;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using Catchy.Sdk;

namespace Catchy
{
    public static partial class AsserterExtensions
    {
        /// <summary>
        /// Asserts that <paramref name="condition"/> is true: <c>await Assert.Holds(() =&gt; order.Total == expected * 2)</c>.
        /// A failure shows the value of every part of the condition. The compiler passes the lambda as an expression tree.
        /// It is not an overload of <c>That</c>: a lambda that throws (<c>That(() =&gt; throw ...)</c>) fits any return type
        /// and would match both.
        /// </summary>
        public static ValueAssertions<Expression<Func<bool>>> Holds(this Asserter a, Expression<Func<bool>> condition,
            [CallerArgumentExpression(nameof(a))] string? aExpr = null,
            [CallerArgumentExpression(nameof(condition))] string? vExpr = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0,
            [CallerMemberName] string? member = null)
        {
            var p = a.NewPipeline(
                        asserterExpr: aExpr,
                        methodName: "Holds",
                        valueExpr: vExpr,
                        file: file, line: line, member: member);
            var chain = new ValueAssertions<Expression<Func<bool>>>(p, condition);
            chain.Op(c => ConditionChecks.Holds(c.GetValue(), vExpr, c.IsSkipped()));
            return chain;
        }
    }

    public static partial class ConditionAssertionsExtensions
    {
        /// <summary>Evaluates the condition again until it is true or <paramref name="timeout"/> passes, every <paramref name="every"/>.</summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<Expression<Func<bool>>> Within(this ValueAssertions<Expression<Func<bool>>> a,
            TimeSpan timeout, TimeSpan? every = null,
            [CallerArgumentExpression(nameof(timeout))] string? expr = null,
            [CallerArgumentExpression(nameof(every))] string? everyExpr = null)
        {
            var opts = TaskExecutionOptionsSlots.GetOrCreate(a.GetPipeline());
            opts.Mode = TaskExecutionMode.Polling;
            opts.Timeout = timeout;
            if (every.HasValue) opts.Interval = every.Value;
            a.Link("Within", expr, everyExpr);
            return a;
        }

        /// <summary>
        /// Evaluates the condition again and again for <paramref name="duration"/>, every <paramref name="every"/>, and fails at the
        /// first evaluation that is false: the condition must hold the whole time.
        /// </summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<Expression<Func<bool>>> During(this ValueAssertions<Expression<Func<bool>>> a, TimeSpan duration, TimeSpan? every = null,
            [CallerArgumentExpression(nameof(duration))] string? expr = null,
            [CallerArgumentExpression(nameof(every))] string? everyExpr = null)
        {
            var opts = TaskExecutionOptionsSlots.GetOrCreate(a.GetPipeline());
            opts.Mode = TaskExecutionMode.During;
            opts.Timeout = duration;
            if (every.HasValue) opts.Interval = every.Value;
            a.Link("During", expr, everyExpr);
            return a;
        }

        /// <summary>Evaluates the condition again, up to <paramref name="times"/> more times, until it is true, waiting <paramref name="every"/> between attempts.</summary>
        [DebuggerHidden, StackTraceHidden]
        public static ValueAssertions<Expression<Func<bool>>> WithRetry(this ValueAssertions<Expression<Func<bool>>> a,
            int times, TimeSpan? every = null,
            [CallerArgumentExpression(nameof(times))] string? expr = null,
            [CallerArgumentExpression(nameof(every))] string? everyExpr = null)
        {
            var opts = TaskExecutionOptionsSlots.GetOrCreate(a.GetPipeline());
            opts.Mode = TaskExecutionMode.Retry;
            opts.MaxRetries = times;
            if (every.HasValue) opts.Interval = every.Value;
            a.Link("WithRetry", expr, everyExpr);
            return a;
        }
    }
}
