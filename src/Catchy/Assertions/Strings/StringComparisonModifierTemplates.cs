using System.Diagnostics;
using System.Text.Json;
using Catchy.Sdk;

namespace Catchy
{
    /// <summary>Provides string comparison mode modifiers for assertion chains.</summary>
    [GenerateTypedOverloads(typeof(JsonDocument), TemplateType = typeof(string))]
    public static partial class StringComparisonModifierTemplates
    {
        /// <summary>Uses ordinal string comparison for subsequent string assertions in the chain.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<string?> UsingOrdinal(this ValueAssertions<string?> a)
        {
            var p = a.GetPipeline();
            p.Settings = p.Settings.Clone(s => s.DefaultStringComparison = StringComparison.Ordinal);
            a.Link("UsingOrdinal");
            return a;
        }

        /// <summary>Uses current-culture string comparison for subsequent string assertions in the chain.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<string?> UsingCurrentCulture(this ValueAssertions<string?> a)
        {
            var p = a.GetPipeline();
            p.Settings = p.Settings.Clone(s => s.DefaultStringComparison = StringComparison.CurrentCulture);
            a.Link("UsingCurrentCulture");
            return a;
        }

        /// <summary>Uses invariant-culture string comparison for subsequent string assertions in the chain.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<string?> UsingInvariantCulture(this ValueAssertions<string?> a)
        {
            var p = a.GetPipeline();
            p.Settings = p.Settings.Clone(s => s.DefaultStringComparison = StringComparison.InvariantCulture);
            a.Link("UsingInvariantCulture");
            return a;
        }

        /// <summary>Enables case-insensitive comparison for subsequent string assertions in the chain.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<string?> IgnoringCase(this ValueAssertions<string?> a)
        {
            var p = a.GetPipeline();
            p.Settings = p.Settings.Clone(s => s.DefaultStringComparison = s.DefaultStringComparison.AddIgnoreCase());
            a.Link("IgnoringCase");
            return a;
        }

        /// <summary>Enables case-sensitive comparison for subsequent string assertions in the chain.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<string?> RespectingCase(this ValueAssertions<string?> a)
        {
            var p = a.GetPipeline();
            p.Settings = p.Settings.Clone(s => s.DefaultStringComparison = s.DefaultStringComparison.RemoveIgnoreCase());
            a.Link("RespectingCase");
            return a;
        }
    }

    /// <summary>Line-ending modifiers for string assertion chains.</summary>
    public static class StringLineEndingModifiers
    {
        /// <summary>
        /// Treats <c>\r\n</c>, <c>\r</c> and <c>\n</c> as the same line ending in the string comparisons of the chain:
        /// <c>Is</c>, <c>IsNot</c>, <c>IsOneOf</c>, <c>Contains</c>, <c>DoesNotContain</c>, <c>ContainsAll</c>,
        /// <c>ContainsAny</c>, <c>StartsWith</c>, <c>DoesNotStartWith</c>, <c>EndsWith</c>, <c>DoesNotEndWith</c>.
        /// </summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<string?> IgnoringLineEndings(this ValueAssertions<string?> a)
        {
            var p = a.GetPipeline();
            p.Settings = p.Settings.Clone(s => s.IgnoreLineEndings = true);
            a.Link("IgnoringLineEndings");
            return a;
        }

        /// <summary>Compares line endings as they are in the string comparisons of the chain.</summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<string?> RespectingLineEndings(this ValueAssertions<string?> a)
        {
            var p = a.GetPipeline();
            p.Settings = p.Settings.Clone(s => s.IgnoreLineEndings = false);
            a.Link("RespectingLineEndings");
            return a;
        }
    }
}
