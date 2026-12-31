using System.Text;

namespace Catchy.Sdk
{
    /// <summary>
    /// Writes an accepted inline snapshot into the test's source: the first argument of the <c>MatchesInlineSnapshot</c>
    /// call on the recorded line becomes a raw string literal of the received text.
    /// </summary>
    internal static class InlineSnapshotWriter
    {
        private const string Method = "MatchesInlineSnapshot";
        private static readonly object _gate = new();
        // Per file, the lines each rewrite added, by the original line of the call: the compiler's line numbers stay those
        // of the original source while earlier rewrites in the same run move the code below them.
        private static readonly Dictionary<string, List<(int Line, int Added)>> _shifts = new(StringComparer.OrdinalIgnoreCase);

        public static void Write(string file, int line, string text)
        {
            lock (_gate)
            {
                var bytes = File.ReadAllBytes(file);
                bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
                var source = new UTF8Encoding(false).GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
                var newline = source.Contains("\r\n") ? "\r\n" : "\n";

                if (!_shifts.TryGetValue(file, out var shifts)) _shifts[file] = shifts = [];
                int current = line + shifts.Where(s => s.Line < line).Sum(s => s.Added);

                int lineStart = LineStart(source, current, file, line);
                int lineEnd = source.IndexOf('\n', lineStart);
                if (lineEnd < 0) lineEnd = source.Length;
                int call = source.IndexOf(Method, lineStart, lineEnd - lineStart, StringComparison.Ordinal);
                if (call < 0) throw new InvalidOperationException($"{Method} is not on line {line} of {file}: the source changed since it was built.");

                int open = source.IndexOf('(', call + Method.Length);
                int start = SkipSpace(source, open + 1);
                int end = LiteralEnd(source, start, file, line);

                var indent = new string(' ', Indentation(source, lineStart) + 4);
                var literal = RawLiteral(text, indent, newline);
                var old = source.Substring(start, end - start);
                var updated = source.Substring(0, start) + literal + source.Substring(end);

                shifts.Add((line, Count(literal, '\n') - Count(old, '\n')));
                File.WriteAllBytes(file, [.. (bom ? new byte[] { 0xEF, 0xBB, 0xBF } : []), .. new UTF8Encoding(false).GetBytes(updated)]);
            }
        }

        private static int LineStart(string source, int line, string file, int originalLine)
        {
            int index = 0;
            for (int k = 1; k < line; k++)
            {
                index = source.IndexOf('\n', index) + 1;
                if (index == 0) throw new InvalidOperationException($"{file} has no line {originalLine}: the source changed since it was built.");
            }
            return index;
        }

        private static int Indentation(string source, int lineStart)
        {
            int k = lineStart;
            while (k < source.Length && (source[k] == ' ' || source[k] == '\t')) k++;
            return k - lineStart;
        }

        private static int SkipSpace(string source, int k)
        {
            while (k < source.Length && char.IsWhiteSpace(source[k])) k++;
            return k;
        }

        // The end of the string literal at start, or start itself when the call has no argument.
        private static int LiteralEnd(string s, int start, string file, int line)
        {
            if (start < s.Length && s[start] == ')') return start;
            if (start < s.Length && s[start] == '$')
                throw new NotSupportedException($"The inline snapshot at {file}:{line} is an interpolated string; write it as a plain literal.");
            if (At(s, start, "\"\"\""))
            {
                int quotes = 0;
                while (start + quotes < s.Length && s[start + quotes] == '"') quotes++;
                var closing = new string('"', quotes);
                int close = s.IndexOf(closing, start + quotes, StringComparison.Ordinal);
                if (close < 0) throw Unreadable(file, line);
                return close + quotes;
            }
            if (At(s, start, "@\""))
            {
                for (int k = start + 2; k < s.Length; k++)
                {
                    if (s[k] != '"') continue;
                    if (k + 1 < s.Length && s[k + 1] == '"') { k++; continue; }
                    return k + 1;
                }
                throw Unreadable(file, line);
            }
            if (At(s, start, "\""))
            {
                for (int k = start + 1; k < s.Length; k++)
                {
                    if (s[k] == '\\') { k++; continue; }
                    if (s[k] == '"') return k + 1;
                }
            }
            throw Unreadable(file, line);
        }

        private static bool At(string s, int index, string token)
            => string.CompareOrdinal(s, index, token, 0, token.Length) == 0;

        private static InvalidOperationException Unreadable(string file, int line)
            => new($"The first argument of {Method} at {file}:{line} is not a string literal Catchy can replace.");

        private static string RawLiteral(string text, string indent, string newline)
        {
            int longest = 0, run = 0;
            foreach (var c in text)
            {
                run = c == '"' ? run + 1 : 0;
                longest = Math.Max(longest, run);
            }
            var quotes = new string('"', Math.Max(3, longest + 1));
            var sb = new StringBuilder(quotes).Append(newline);
            foreach (var content in text.Split('\n'))
            {
                if (content.Length > 0) sb.Append(indent).Append(content);
                sb.Append(newline);
            }
            return sb.Append(indent).Append(quotes).ToString();
        }

        private static int Count(string s, char c) => s.Count(x => x == c);
    }
}
