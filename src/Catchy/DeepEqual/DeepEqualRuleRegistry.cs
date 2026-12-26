namespace Catchy.Sdk
{
    public static class DeepEqualRuleRegistry
    {
        private static readonly Dictionary<(Type, Type), DeepEqualRuleEntry> _rules = [];
        private static readonly object _lock = new();

        public static void Register<TSource, TTarget>(
            Func<TSource, TTarget, bool> compare, bool replace = true)
            => Register(DeepEqualRuleEntry.Of(compare, null), replace, typeof(TSource), typeof(TTarget));

        internal static void Register<TSource, TTarget>(CompiledDeepEqualRule<TSource, TTarget> rule, bool replace = true)
            => Register(DeepEqualRuleEntry.Of<TSource, TTarget>(rule.AreEqual, rule.Differences), replace, typeof(TSource), typeof(TTarget));

        private static void Register(DeepEqualRuleEntry entry, bool replace, Type source, Type target)
        {
            lock (_lock)
            {
                if (!replace && _rules.ContainsKey((source, target))) return;
                _rules[(source, target)] = entry;
            }
        }

        /// <summary>Returns true if a rule is already registered for the given type pair.</summary>
        public static bool HasRule<TSource, TTarget>()
        {
            lock (_lock) return _rules.ContainsKey((typeof(TSource), typeof(TTarget)));
        }

        public static bool TryCompare(object? a, object? b, out bool result)
        {
            result = false;
            if (a is null || b is null) return false;
            lock (_lock)
            {
                if (_rules.TryGetValue((a.GetType(), b.GetType()), out var entry))
                {
                    result = entry.Compare(a, b);
                    return true;
                }
            }
            return false;
        }

        internal static DeepEqualRuleEntry? Find(object a, object b)
        {
            lock (_lock) return _rules.TryGetValue((a.GetType(), b.GetType()), out var entry) ? entry : null;
        }
    }
}
