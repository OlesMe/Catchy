using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Catchy.Sdk
{
    internal static class DeepEqualEngine
    {
        private const string ReflectionWarning =
      "Deep equality uses reflection for unknown types. " +
      "Decorate your types with [Assertable] to generate AOT-safe comparators.";

        [RequiresUnreferencedCode(ReflectionWarning)]
        public static bool AreEqualObjects(object? a, object? b, EqualsOptions opts,
            DeepEqualRuleContainer? localRules = null)
        {
            var visited = new HashSet<(int, int)>();
            return AreEqual(a, b, opts, visited, 0, localRules);
        }

        private const int MaxDiffs = 20;

        /// <summary>
        /// The differences between two values, one line per difference, each with the path to it
        /// (<c>Lines[1].Qty: 2 != 5</c>). Members and collection items are followed down to the values that differ;
        /// values compared by a rule, strings, numbers and other BCL values are reported whole.
        /// </summary>
        [RequiresUnreferencedCode(ReflectionWarning)]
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

        [RequiresUnreferencedCode(ReflectionWarning)]
        private static void Diff(string path, object? a, object? b, EqualsOptions opts,
            DeepEqualRuleContainer? localRules, List<string> diffs, HashSet<(int, int)> visited, int depth)
        {
            if (diffs.Count > MaxDiffs || AreEqualObjects(a, b, opts, localRules)) return;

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

            var typeA = a.GetType();
            var typeB = b.GetType();
            bool crossType = typeA != typeB;
            var propsA = ReflectionMappingCache.GetReadableProperties(typeA);

            foreach (var propA in propsA)
            {
                if (opts.ShouldExclude(propA.Name)) continue;
                var member = path.Length == 0 ? propA.Name : $"{path}.{propA.Name}";

                PropertyInfo? propB = null;
                if (crossType)
                {
                    propB = ReflectionMappingCache.TryGetProperty(typeB, propA.Name);
                    if (propB is null)
                    {
                        if (!opts.IgnoreExtraProperties)
                            diffs.Add($"  {member}: present on actual, missing on expected");
                        continue;
                    }
                }

                var valA = propA.GetValue(a);
                var valB = crossType ? propB!.GetValue(b) : propA.GetValue(b);
                if (opts.IgnoreNullProperties && valA is null && valB is null) continue;
                Diff(member, valA, valB, opts, localRules, diffs, visited, depth + 1);
            }

            if (!crossType || opts.IgnoreExtraProperties) return;

            var propNamesA = new HashSet<string>(propsA.Select(p => p.Name), StringComparer.Ordinal);
            foreach (var propB2 in ReflectionMappingCache.GetReadableProperties(typeB))
            {
                if (!propNamesA.Contains(propB2.Name))
                    diffs.Add($"  {(path.Length == 0 ? propB2.Name : $"{path}.{propB2.Name}")}: missing on actual, present on expected");
            }
        }

        [RequiresUnreferencedCode(ReflectionWarning)]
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
            return IsBclValue(a.GetType()) || IsBclValue(b.GetType());
        }

        private static bool IsBclValue(Type t)
            => t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal)
            || (t.Namespace is { } ns && (ns == "System" || ns.StartsWith("System.", StringComparison.Ordinal)));

        internal static bool AreEqualSkippingRegistry(object? a, object? b, EqualsOptions opts)
        {
            var visited = new HashSet<(int, int)>();
            return AreEqual(a, b, opts, visited, 0, instanceRules: null, skipRegistry: true);
        }

        [RequiresUnreferencedCode(ReflectionWarning)]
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

            int hA = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(a);
            int hB = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(b);
            if (!visited.Add((hA, hB)))
                return opts.IgnoreCyclicReferences;

            return ArePropertiesEqual(a, b, typeA, typeB, opts, visited, depth, instanceRules);
        }

        private static bool ArePropertiesEqual(object a, object b, Type typeA, Type typeB,
            EqualsOptions opts, HashSet<(int, int)> visited, int depth, DeepEqualRuleContainer? localRules)
        {
            var propsA = ReflectionMappingCache.GetReadableProperties(typeA);
            bool crossType = typeA != typeB;

            foreach (var propA in propsA)
            {
                if (opts.ShouldExclude(propA.Name)) continue;

                PropertyInfo? propB = null;
                if (crossType)
                {
                    propB = ReflectionMappingCache.TryGetProperty(typeB, propA.Name);
                    if (propB is null)
                    {
                        if (opts.IgnoreExtraProperties) continue;
                        return false;
                    }
                }

                var valA = propA.GetValue(a);
                var valB = crossType ? propB!.GetValue(b) : propA.GetValue(b);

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

    internal static class ReflectionMappingCache
    {
        private static readonly Dictionary<Type, PropertyInfo[]> _arrayCache = [];
        private static readonly Dictionary<Type, Dictionary<string, PropertyInfo>> _dictCache = [];
        private static readonly object _lock = new();

        public static PropertyInfo[] GetReadableProperties(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)]
            Type type)
        {
            lock (_lock)
            {
                if (_arrayCache.TryGetValue(type, out var cached)) return cached;
                var props = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
                    .ToArray();
                _arrayCache[type] = props;
                return props;
            }
        }

        public static PropertyInfo? TryGetProperty(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] 
            Type type, string name)
        {
            lock (_lock)
            {
                if (!_dictCache.TryGetValue(type, out var dict))
                {
                    dict = GetReadableProperties(type)
                        .ToDictionary(p => p.Name, StringComparer.Ordinal);
                    _dictCache[type] = dict;
                }
                dict.TryGetValue(name, out var prop);
                return prop;
            }
        }
    }
}
