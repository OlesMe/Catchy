using System.Diagnostics;
using System.Runtime.CompilerServices;
using Catchy.Sdk;

namespace Catchy
{
    /// <summary>Snapshot assertions: the value, written as text, against a stored or inline expected text.</summary>
    public static class SnapshotAssertions
    {
        /// <summary>
        /// Asserts that the value, as text, matches its snapshot file next to the test:
        /// <c>&lt;file&gt;.&lt;test&gt;[.&lt;name&gt;].verified.json</c>, or <c>.txt</c> for a string. A string is written as it
        /// is, any other value as indented JSON of its members. A mismatch, or a snapshot not written yet, fails and
        /// writes the <c>.received</c> file beside it; accept it by renaming it, or with
        /// <see cref="SnapshotSettings.AcceptVariable"/>. Give a <paramref name="name"/> to a test with several snapshots,
        /// or run once per case.
        /// </summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<T> MatchesSnapshot<[ComparedByMembers] T>(this ValueAssertions<T> a, string? name = null,
            [CallerArgumentExpression(nameof(name))] string? nameExpr = null)
        {
            a.Link("MatchesSnapshot", nameExpr);
            a.Op(c => SnapshotChecks.MatchesFile(() => c.GetValue(), c.GetPipeline(), name, c.IsSkipped()));
            return a;
        }

        /// <summary>
        /// Asserts that the value, as text, is <paramref name="expected"/>, the snapshot written in the test itself.
        /// Leave it out to start one: the failure shows the text, and with <see cref="SnapshotSettings.AcceptVariable"/>
        /// set the received text is written into the source as a raw string literal.
        /// </summary>
        [DebuggerHidden, StackTraceHidden, AssertionMethod]
        public static ValueAssertions<T> MatchesInlineSnapshot<[ComparedByMembers] T>(this ValueAssertions<T> a, string? expected = null,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            a.Link("MatchesInlineSnapshot");
            a.Op(c => SnapshotChecks.MatchesInline(() => c.GetValue(), c.GetPipeline(), expected, file, line, c.IsSkipped()));
            return a;
        }
    }
}
