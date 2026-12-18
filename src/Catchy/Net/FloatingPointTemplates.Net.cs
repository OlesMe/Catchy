using System.Diagnostics;
using Catchy.Sdk;

namespace Catchy
{
    public static partial class FloatingPointTemplates
    {
        /// <summary>Asserts that the value is finite (not infinity and not NaN).</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<double> IsFinite(this ValueAssertions<double> a)
        { a.Link("IsFinite"); a.Op(a => CheckOperation.Sync(() => double.IsFinite(a.GetValue()), () => $"Expected {a.GetValue()} to be finite", a.IsSkipped())); return a; }

        /// <summary>Asserts that the nullable value is present and finite (not infinity and not NaN).</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<double?> IsFinite(this ValueAssertions<double?> a)
        { a.Link("IsFinite"); a.Op(a => CheckOperation.Sync(() => a.GetValue() is { } v && double.IsFinite(v), () => { var nv = a.GetValue(); return !nv.HasValue ? "Expected a value, but was null" : $"Expected {nv.Value} to be finite"; }, a.IsSkipped())); return a; }
    }
}
