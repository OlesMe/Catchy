using System.Collections;

namespace Catchy.Sdk
{
    internal static class DeepEqualEngine
    {
        public static bool AreEqualObjects(object? a, object? b, EqualsOptions opts,
            DeepEqualRuleContainer? localRules = null)
        {
            var visited = new HashSet<(int, int)>();
            return AreEqual(a, b, opts, visited, 0, localRules);
        }

        private const int MaxDiffs = 20;

        /// <summary>
        /// The line a failed equivalence adds to say how the values were compared: the options that differ from the
        /// defaults and the types with a rule of the chain or the asserter. Empty when everything is the default.
        /// </summary>
        public static string DescribeComparison(EqualsOptions opts, DeepEqualRuleContainer? localRules)
        {
            var options = opts.Describe();
            var rules = localRules?.Describe() ?? [];
            var parts = new List<string>();
            if (options.Length > 0) parts.Add(options);
            if (rules.Count > 0) parts.Add($"rules for {string.Join(", ", rules)}");
            return parts.Count == 0 ? "" : $"\n  compared with: {string.Join("; ", parts)}";
        }

        /// <summary>
        /// The differences between two values, one line per difference, each with the path to it
        /// (<c>Lines[1].Qty: 2 != 5</c>). Members and collection items are followed down to the values that differ;
        /// values compared by a rule, strings, numbers and other BCL values are reported whole.
        /// </summary>
        public static IEnumerable<string> GetDiffs(object? a, object? b, EqualsOptions opts,
            DeepEqualRuleContainer? localRules = null)
        {
            if (a is null || b is null) return [];
            var diffs = new List<string>();
            Diff("", a, b, opts, localRules, diffs, new HashSet<(int, int)>(), 0);
            if (diffs.Count > MaxDiffs)
            {
                var more = diffs.Count - MaxDiffs;
                diffs = [.. diffs.Take(MaxDiffs), $"  … {more} more difference(s)"];
            }
            return diffs;
        }

        private static void Diff(string path, object? a, object? b, EqualsOptions opts,
            DeepEqualRuleContainer? localRules, List<string> diffs, HashSet<(int, int)> visited, int depth)
        {
            if (diffs.Count > MaxDiffs || AreEqualObjects(a, b, opts, localRules)) return;

            // A rule's own differences say what it compared, aliases included; a rule given as a function reports none.
            if (a is not null && b is not null
                && (localRules?.Find(a, b) ?? DeepEqualRuleRegistry.Find(a, b)) is { Differences: { } ruleDiffs })
            {
                var lines = ruleDiffs(a, b).ToList();
                if (lines.Count == 0)
                    diffs.Add($"  {Name(path)}: {ValueFormatter.Format(a)} != {ValueFormatter.Format(b)}");
                foreach (var line in lines)
                    diffs.Add(path.Length == 0 ? line : $"  {path}.{line.TrimStart()}");
                return;
            }

            if (a is null || b is null || depth > 20 || IsWhole(a, b, localRules, depth))
            {
                diffs.Add($"  {Name(path)}: {ValueFormatter.Format(a)} != {ValueFormatter.Format(b)}");
                return;
            }

            if (a is IEnumerable ea && b is IEnumerable eb)
            {
                DiffItems(path, ea.Cast<object?>().ToList(), eb.Cast<object?>().ToList(), opts, localRules, diffs, visited, depth);
                return;
            }

            if (!visited.Add((System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(a),
                    System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(b))))
                return;

            var shapeA = ShapeOf(a.GetType());
            var shapeB = ShapeOf(b.GetType());
            bool crossType = shapeA != shapeB;

            foreach (var memberA in shapeA.Members)
            {
                if (opts.ShouldExclude(memberA.Name)) continue;
                var member = path.Length == 0 ? memberA.Name : $"{path}.{memberA.Name}";

                var memberB = crossType ? shapeB.Find(memberA.Name, opts.IgnoreMemberNameCase) : memberA;
                if (memberB is null)
                {
                    if (!opts.IgnoreExtraProperties)
                        diffs.Add($"  {member}: present on actual, missing on expected");
                    continue;
                }

                var valA = memberA.Get(a);
                var valB = memberB.Get(b);
                if (opts.IgnoreNullProperties && valA is null && valB is null) continue;
                Diff(member, valA, valB, opts, localRules, diffs, visited, depth + 1);
            }

            if (!crossType || opts.IgnoreExtraProperties) return;

            var namesA = new HashSet<string>(shapeA.Members.Select(m => m.Name),
                opts.IgnoreMemberNameCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            foreach (var memberB in shapeB.Members.Where(m => !namesA.Contains(m.Name) && !opts.ShouldExclude(m.Name)))
                diffs.Add($"  {(path.Length == 0 ? memberB.Name : $"{path}.{memberB.Name}")}: missing on actual, present on expected");
        }

        private static void DiffItems(string path, List<object?> listA, List<object?> listB, EqualsOptions opts,
            DeepEqualRuleContainer? localRules, List<string> diffs, HashSet<(int, int)> visited, int depth)
        {
            if (opts.IgnoreCollectionOrder)
            {
                var (extra, missing) = Unmatched(listA, listB, (x, y) => AreEqualObjects(x, y, opts, localRules));
                if (missing.Count > 0) diffs.Add($"  {Name(path)}: missing {ValueFormatter.Format(missing)}");
                if (extra.Count > 0) diffs.Add($"  {Name(path)}: extra {ValueFormatter.Format(extra)}");
                return;
            }

            int common = Math.Min(listA.Count, listB.Count);
            for (int i = 0; i < common; i++)
                Diff($"{path}[{i}]", listA[i], listB[i], opts, localRules, diffs, visited, depth + 1);
            for (int i = common; i < listB.Count && diffs.Count <= MaxDiffs; i++)
                diffs.Add($"  {path}[{i}]: missing, expected {ValueFormatter.Format(listB[i])}");
            for (int i = common; i < listA.Count && diffs.Count <= MaxDiffs; i++)
                diffs.Add($"  {path}[{i}]: extra {ValueFormatter.Format(listA[i])}");
        }

        /// <summary>
        /// Items of <paramref name="actual"/> without a match in <paramref name="expected"/> (extra) and items of
        /// <paramref name="expected"/> left without a match (missing), each item matched at most once.
        /// </summary>
        internal static (List<T> extra, List<T> missing) Unmatched<T>(IEnumerable<T> actual, IEnumerable<T> expected,
            Func<T, T, bool> equal)
        {
            var missing = new List<T>(expected);
            var extra = new List<T>();
            foreach (var x in actual)
            {
                int idx = missing.FindIndex(e => equal(x, e));
                if (idx < 0) extra.Add(x); else missing.RemoveAt(idx);
            }
            return (extra, missing);
        }

        private static string Name(string path) => path.Length == 0 ? "value" : path;

        // Values reported whole rather than member by member: strings, numbers, enums and other BCL values (DateTime, Guid,
        // Uri, ...), whose members say nothing a reader needs, and nested values a rule compares. The compared values
        // themselves are always followed into their members, also when a rule (such as a type mapping) compares them.
        private static bool IsWhole(object a, object b, DeepEqualRuleContainer? localRules, int depth)
        {
            if (depth > 0 && (localRules?.TryCompare(a, b, out _) == true || DeepEqualRuleRegistry.TryCompare(a, b, out _)))
                return true;
            if (a is IEnumerable && b is IEnumerable && a is not string && b is not string) return false;
            return IsComparedWhole(a.GetType()) || IsComparedWhole(b.GetType());
        }

        // Strings, numbers, enums and the other BCL values compare with Equals; key-value pairs and tuples hold values of
        // their own and are compared member by member.
        internal static bool IsComparedWhole(Type t)
        {
            if (t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal)) return true;
            if (t.Namespace is not { } ns || (ns != "System" && !ns.StartsWith("System.", StringComparison.Ordinal))) return false;
            if (!t.IsGenericType) return true;
            var name = t.Name;
            return !(t.GetGenericTypeDefinition() == typeof(KeyValuePair<,>)
                || name.StartsWith("Tuple`", StringComparison.Ordinal)
                || name.StartsWith("ValueTuple`", StringComparison.Ordinal));
        }

        // The members to compare: the generated shape, else one read by reflection. NativeAOT has only generated ones.
        private static TypeShape ShapeOf(Type type)
            => TypeShapes.Get(type) ?? throw new NotSupportedException(
                $"{TypeHelper.FriendlyName(type)} is compared member by member, and under NativeAOT its members come from the "
                + "source generator, which sees the types passed to IsEquivalentTo, ContainsEquivalentOf, IsDeepCloneOf and "
                + "DeepEqualRule. For a type known only at run time (a subtype, an implementation of an interface), add "
                + $"[assembly: ComparedByMembers(typeof({TypeHelper.FriendlyName(type)}))].");

        internal static bool AreEqualSkippingRegistry(object? a, object? b, EqualsOptions opts)
        {
            var visited = new HashSet<(int, int)>();
            return AreEqual(a, b, opts, visited, 0, instanceRules: null, skipRegistry: true);
        }

        // A rule that compares members by name: the members of a against the same-named members of b, at the top level
        // only (below it the values compare as usual, rules included), leaving out the names a rule handles itself.

        internal static bool AreMembersEqual(object? a, object? b, ISet<string> skipSource, ISet<string> skipTarget)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a is null || b is null) return false;
            var opts = new EqualsOptions();
            var visited = new HashSet<(int, int)>();
            var shapeB = ShapeOf(b.GetType());
            foreach (var memberA in ShapeOf(a.GetType()).Members)
            {
                if (skipSource.Contains(memberA.Name)) continue;
                var memberB = shapeB.Find(memberA.Name, ignoreCase: false);
                if (memberB is null || skipTarget.Contains(memberB.Name)) return false;
                if (!AreEqual(memberA.Get(a), memberB.Get(b), opts, visited, 1)) return false;
            }
            return true;
        }

        internal static IEnumerable<string> MemberDiffs(object? a, object? b, ISet<string> skipSource, ISet<string> skipTarget)
        {
            if (a is null || b is null) return ReferenceEquals(a, b) ? [] : [$"  {ValueFormatter.Format(a)} != {ValueFormatter.Format(b)}"];
            var opts = new EqualsOptions();
            var diffs = new List<string>();
            var visited = new HashSet<(int, int)>();
            var shapeB = ShapeOf(b.GetType());
            foreach (var memberA in ShapeOf(a.GetType()).Members)
            {
                if (skipSource.Contains(memberA.Name)) continue;
                var memberB = shapeB.Find(memberA.Name, ignoreCase: false);
                if (memberB is null || skipTarget.Contains(memberB.Name))
                    diffs.Add($"  {memberA.Name}: present on actual, missing on expected");
                else
                    Diff(memberA.Name, memberA.Get(a), memberB.Get(b), opts, null, diffs, visited, 1);
            }
            return diffs;
        }

        internal static bool AreEqual(object? a, object? b, EqualsOptions opts,
            HashSet<(int, int)> visited, int depth, DeepEqualRuleContainer? instanceRules = null,
            bool skipRegistry = false)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a is null || b is null) return false;
            if (depth > 20) return Equals(a, b);

            if (instanceRules?.TryCompare(a, b, out var ir) == true) return ir;

            if (!skipRegistry && DeepEqualRuleRegistry.TryCompare(a, b, out var rr)) return rr;

            var typeA = a.GetType();
            var typeB = b.GetType();

            if (typeA == typeof(string) && typeB == typeof(string))
                return string.Equals((string)a, (string)b, opts.StringComparison);

            if (IsNumeric(typeA) && IsNumeric(typeB))
            {
                if (opts.FloatTolerance.HasValue && (typeA == typeof(double) || typeA == typeof(float)))
                    return Math.Abs(Convert.ToDouble(a) - Convert.ToDouble(b)) <= opts.FloatTolerance.Value;
                return Convert.ToDecimal(a) == Convert.ToDecimal(b);
            }

            if (a is IEnumerable ea && b is IEnumerable eb)
                return AreEnumerablesEqual(ea, eb, opts, visited, depth, instanceRules);

            if (IsComparedWhole(typeA) || IsComparedWhole(typeB)) return a.Equals(b);

            int hA = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(a);
            int hB = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(b);
            if (!visited.Add((hA, hB)))
                return opts.IgnoreCyclicReferences;

            return AreMembersEqual(a, b, typeA, typeB, opts, visited, depth, instanceRules);
        }

        private static bool AreMembersEqual(object a, object b, Type typeA, Type typeB,
            EqualsOptions opts, HashSet<(int, int)> visited, int depth, DeepEqualRuleContainer? localRules)
        {
            var shapeA = ShapeOf(typeA);
            var shapeB = typeA == typeB ? shapeA : ShapeOf(typeB);

            foreach (var memberA in shapeA.Members)
            {
                if (opts.ShouldExclude(memberA.Name)) continue;

                var memberB = shapeA == shapeB ? memberA : shapeB.Find(memberA.Name, opts.IgnoreMemberNameCase);
                if (memberB is null)
                {
                    if (opts.IgnoreExtraProperties) continue;
                    return false;
                }

                var valA = memberA.Get(a);
                var valB = memberB.Get(b);

                if (opts.IgnoreNullProperties && valA is null && valB is null) continue;
                if (!AreEqual(valA, valB, opts, visited, depth + 1, localRules)) return false;
            }
            return true;
        }

        private static bool AreEnumerablesEqual(IEnumerable ea, IEnumerable eb, EqualsOptions opts,
            HashSet<(int, int)> visited, int depth, DeepEqualRuleContainer? localRules)
        {
            var listA = ea.Cast<object?>().ToList();
            var listB = eb.Cast<object?>().ToList();
            if (listA.Count != listB.Count) return false;

            if (opts.IgnoreCollectionOrder)
            {
                var remB = new List<object?>(listB);
                foreach (var itemA in listA)
                {
                    int idx = remB.FindIndex(itemB => AreEqual(itemA, itemB, opts, visited, depth + 1, localRules));
                    if (idx < 0) return false;
                    remB.RemoveAt(idx);
                }
                return remB.Count == 0;
            }

            for (int i = 0; i < listA.Count; i++)
                if (!AreEqual(listA[i], listB[i], opts, visited, depth + 1, localRules)) return false;
            return true;
        }

        private static bool IsNumeric(Type t) =>
            t == typeof(byte) || t == typeof(sbyte) || t == typeof(short) || t == typeof(ushort)
            || t == typeof(int) || t == typeof(uint) || t == typeof(long) || t == typeof(ulong)
            || t == typeof(float) || t == typeof(double) || t == typeof(decimal);
    }
}
