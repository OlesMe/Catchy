using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using Catchy.Sdk;

namespace Catchy
{
    public static partial class IntegerAssertionsExtensions
    {
        // Int128 — 128-bit signed integer, non-nullable
        /// <summary>Asserts that the value is even.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<Int128> IsEven(this ValueAssertions<Int128> a)
        { a.Link("IsEven"); a.Op(a => CheckOperation.Sync(() => a.GetValue() % 2 == 0, () => $"Expected {a.GetValue()} to be even", a.IsSkipped())); return a; }

        /// <summary>Asserts that the value is odd.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<Int128> IsOdd(this ValueAssertions<Int128> a)
        { a.Link("IsOdd"); a.Op(a => CheckOperation.Sync(() => a.GetValue() % 2 != 0, () => $"Expected {a.GetValue()} to be odd", a.IsSkipped())); return a; }

        /// <summary>Asserts that the value is a multiple of <paramref name="divisor"/>.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<Int128> IsMultipleOf(this ValueAssertions<Int128> a, Int128 divisor,
            [CallerArgumentExpression(nameof(divisor))] string? expr = null)
        { a.Link("IsMultipleOf", expr); a.Op(a => CheckOperation.Sync(() => divisor != 0 && a.GetValue() % divisor == 0, () => divisor == 0 ? "Divisor cannot be zero" : $"Expected {a.GetValue()} to be a multiple of {ExprFormat.Inline(divisor, expr)}", a.IsSkipped())); return a; }

        // Int128? — nullable
        /// <summary>Asserts that the nullable value is present and even.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<Int128?> IsEven(this ValueAssertions<Int128?> a)
        { a.Link("IsEven"); a.Op(a => CheckOperation.Sync(() => a.GetValue() is { } v && v % 2 == 0, () => { var nv = a.GetValue(); return !nv.HasValue ? "Expected a value, but was null" : $"Expected {nv.Value} to be even"; }, a.IsSkipped())); return a; }

        /// <summary>Asserts that the nullable value is present and odd.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<Int128?> IsOdd(this ValueAssertions<Int128?> a)
        { a.Link("IsOdd"); a.Op(a => CheckOperation.Sync(() => a.GetValue() is { } v && v % 2 != 0, () => { var nv = a.GetValue(); return !nv.HasValue ? "Expected a value, but was null" : $"Expected {nv.Value} to be odd"; }, a.IsSkipped())); return a; }

        /// <summary>Asserts that the nullable value is present and a multiple of <paramref name="divisor"/>.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<Int128?> IsMultipleOf(this ValueAssertions<Int128?> a, Int128 divisor,
            [CallerArgumentExpression(nameof(divisor))] string? expr = null)
        { a.Link("IsMultipleOf", expr); a.Op(a => CheckOperation.Sync(() => a.GetValue() is { } v && divisor != 0 && v % divisor == 0, () => { var nv = a.GetValue(); return !nv.HasValue ? "Expected a value, but was null" : divisor == 0 ? "Divisor cannot be zero" : $"Expected {nv.Value} to be a multiple of {ExprFormat.Inline(divisor, expr)}"; }, a.IsSkipped())); return a; }

        // UInt128 — 128-bit unsigned integer
        /// <summary>Asserts that the value is even.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<UInt128> IsEven(this ValueAssertions<UInt128> a)
        { a.Link("IsEven"); a.Op(a => CheckOperation.Sync(() => a.GetValue() % 2 == 0, () => $"Expected {a.GetValue()} to be even", a.IsSkipped())); return a; }

        /// <summary>Asserts that the value is odd.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<UInt128> IsOdd(this ValueAssertions<UInt128> a)
        { a.Link("IsOdd"); a.Op(a => CheckOperation.Sync(() => a.GetValue() % 2 != 0, () => $"Expected {a.GetValue()} to be odd", a.IsSkipped())); return a; }
    }
}
