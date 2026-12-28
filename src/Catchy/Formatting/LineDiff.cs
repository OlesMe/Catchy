using System.Globalization;
using System.Text;

namespace Catchy.Sdk
{
    /// <summary>A line diff of two texts for a failure message: changed lines marked - and +, two lines of context.</summary>
    internal static class LineDiff
    {
        private const int Context = 2;
        private const int MaxLines = 40;
        // Above this many cells the changed middle is shown as removed and added whole instead of line by line.
        private const long MaxCells = 1_000_000;

        private enum Kind { Same, Removed, Added }

        /// <summary>The diff of <paramref name="expected"/> and <paramref name="actual"/>, each line indented by two spaces.</summary>
        public static string Build(string expected, string actual)
        {
            var edits = Edits(expected.Split('\n'), actual.Split('\n'));
            var sb = new StringBuilder();
            int written = 0, i = 0;
            while (i < edits.Count)
            {
                if (edits[i].Kind == Kind.Same) { i++; continue; }

                int start = Math.Max(0, i - Context);
                int end = i;
                // A hunk runs on while the next change is within two context runs.
                while (end < edits.Count)
                {
                    if (edits[end].Kind != Kind.Same) { end++; continue; }
                    int next = end;
                    while (next < edits.Count && edits[next].Kind == Kind.Same) next++;
                    if (next == edits.Count || next - end > 2 * Context) break;
                    end = next;
                }
                end = Math.Min(edits.Count, end + Context);

                sb.Append("\n  @@ line ").Append(edits[start].Line.ToString(CultureInfo.InvariantCulture));
                for (int k = start; k < end; k++)
                {
                    if (written == MaxLines)
                    {
                        sb.Append("\n  … more lines differ");
                        return sb.ToString();
                    }
                    var e = edits[k];
                    sb.Append("\n  ").Append(e.Kind switch { Kind.Removed => "- ", Kind.Added => "+ ", _ => "  " }).Append(e.Text);
                    written++;
                }
                i = end;
            }
            return sb.ToString();
        }

        private readonly struct Edit(Kind kind, string text, int line)
        {
            public Kind Kind { get; } = kind;
            public string Text { get; } = text;
            // The 1-based line in the expected text (for an added line: the line it comes before).
            public int Line { get; } = line;
        }

        private static List<Edit> Edits(string[] a, string[] b)
        {
            int prefix = 0;
            while (prefix < a.Length && prefix < b.Length && a[prefix] == b[prefix]) prefix++;
            int suffix = 0;
            while (suffix < a.Length - prefix && suffix < b.Length - prefix && a[a.Length - 1 - suffix] == b[b.Length - 1 - suffix]) suffix++;

            var edits = new List<Edit>();
            for (int k = 0; k < prefix; k++) edits.Add(new Edit(Kind.Same, a[k], k + 1));
            Middle(a, b, prefix, a.Length - suffix, prefix, b.Length - suffix, edits);
            for (int k = a.Length - suffix; k < a.Length; k++) edits.Add(new Edit(Kind.Same, a[k], k + 1));
            return edits;
        }

        private static void Middle(string[] a, string[] b, int a0, int a1, int b0, int b1, List<Edit> edits)
        {
            int n = a1 - a0, m = b1 - b0;
            if ((long)n * m > MaxCells)
            {
                for (int k = a0; k < a1; k++) edits.Add(new Edit(Kind.Removed, a[k], k + 1));
                for (int k = b0; k < b1; k++) edits.Add(new Edit(Kind.Added, b[k], a1 + 1));
                return;
            }
            // Longest common subsequence, filled from the end so the walk below goes forward.
            var lcs = new int[n + 1][];
            for (int i = 0; i <= n; i++) lcs[i] = new int[m + 1];
            for (int i = n - 1; i >= 0; i--)
                for (int j = m - 1; j >= 0; j--)
                    lcs[i][j] = a[a0 + i] == b[b0 + j] ? lcs[i + 1][j + 1] + 1 : Math.Max(lcs[i + 1][j], lcs[i][j + 1]);

            int x = 0, y = 0;
            while (x < n || y < m)
            {
                if (x < n && y < m && a[a0 + x] == b[b0 + y]) { edits.Add(new Edit(Kind.Same, a[a0 + x], a0 + x + 1)); x++; y++; }
                else if (x < n && (y == m || lcs[x + 1][y] >= lcs[x][y + 1])) { edits.Add(new Edit(Kind.Removed, a[a0 + x], a0 + x + 1)); x++; }
                else { edits.Add(new Edit(Kind.Added, b[b0 + y], a0 + x + 1)); y++; }
            }
        }
    }
}
