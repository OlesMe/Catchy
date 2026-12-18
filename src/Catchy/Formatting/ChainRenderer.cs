using System.Text;

namespace Catchy.Sdk
{
    public static class ChainRenderer
    {
        public static (string chain, IReadOnlyList<(string ph, string full)> truncations) Render(
            IReadOnlyList<string> links, int maxLen = 60)
        {
            if (maxLen < 20) maxLen = 20;

            var trunc = new List<(string, string)>();
            var sb = new StringBuilder();
            int n = 1;

            foreach (var link in links)
            {
                if (string.IsNullOrEmpty(link)) continue;
                if (link.Length > maxLen)
                {
                    var ph = "t" + n++;
                    trunc.Add((ph, link));
                    sb.Append(Shorten(link, maxLen, "…[" + ph + "]"));
                }
                else
                {
                    sb.Append(link);
                }
            }

            return (sb.ToString(), trunc);
        }

        // A long link keeps its call structure: a lambda body is replaced as a whole, a long argument is cut in the middle
        // inside its parentheses. Only a link without any brackets is cut as plain text. The full text goes to the footnote.
        private static string Shorten(string link, int maxLen, string marker)
        {
            var groups = Groups(link);

            var braces = groups.Where(g => g.Open == '{' && g.Content(link).Trim().Length > marker.Length)
                .OrderBy(g => g.Depth).ThenByDescending(g => g.Length).FirstOrDefault();
            if (braces is not null)
                return link.Substring(0, braces.Start + 1) + " " + marker + " " + link.Substring(braces.End);

            var arg = groups.Where(g => g.Open != '{' && g.Depth == 0).OrderByDescending(g => g.Length).FirstOrDefault();
            if (arg is not null)
            {
                int room = maxLen - (link.Length - arg.Length) - marker.Length;
                int side = Math.Max(4, room / 2);
                if (arg.Length > 2 * side + marker.Length)
                    return link.Substring(0, arg.Start + 1 + side) + marker + link.Substring(arg.End - side);
                return link;
            }

            int plain = Math.Max(6, (maxLen - marker.Length) / 2);
            return link.Substring(0, plain) + marker + link.Substring(link.Length - plain);
        }

        private sealed record Group(char Open, int Start, int End, int Depth)
        {
            public int Length => End - Start - 1;
            public string Content(string s) => s.Substring(Start + 1, Length);
        }

        // The matched (), [] and {} of a link, outside string and character literals; empty when they do not balance.
        private static List<Group> Groups(string s)
        {
            var result = new List<Group>();
            var stack = new Stack<(char Open, int Start)>();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '"' || c == '\'')
                {
                    for (i++; i < s.Length && s[i] != c; i++) if (s[i] == '\\') i++;
                    continue;
                }
                if (c is '(' or '[' or '{') stack.Push((c, i));
                else if (c is ')' or ']' or '}')
                {
                    if (stack.Count == 0) return [];
                    var (open, start) = stack.Pop();
                    if ((open, c) is not (('(', ')') or ('[', ']') or ('{', '}'))) return [];
                    result.Add(new Group(open, start, i, stack.Count));
                }
            }
            return stack.Count == 0 ? result : [];
        }
    }
}
