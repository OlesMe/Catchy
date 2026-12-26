namespace Catchy.Sdk
{
    /// <summary>
    /// Per-asserter collection of deep-equal rules.
    /// Lookup order: per-chain → this container → global <see cref="DeepEqualRuleRegistry"/>.
    /// </summary>
    // A rule for one type pair: how it compares and, for a DeepEqualRule, the differences it reports.
    internal sealed record DeepEqualRuleEntry(
        Func<object?, object?, bool> Compare,
        Func<object?, object?, IEnumerable<string>>? Differences)
    {
        public static DeepEqualRuleEntry Of<TSource, TTarget>(
            Func<TSource, TTarget, bool> compare, Func<TSource, TTarget, IEnumerable<string>>? differences)
            => new((a, b) => a is TSource s && b is TTarget t && compare(s, t),
                differences is null ? null : (a, b) => a is TSource s && b is TTarget t ? differences(s, t) : []);
    }

    public sealed class DeepEqualRuleContainer
    {
        private readonly Dictionary<(Type, Type), DeepEqualRuleEntry> _rules = [];
        private readonly object _lock = new();

        public void Add<TSource, TTarget>(DeepEqualRule<TSource, TTarget> rule, bool replace = true)
        {
            var compiled = rule.GetCompiled();
            Add(DeepEqualRuleEntry.Of<TSource, TTarget>(compiled.AreEqual, compiled.Differences), replace, typeof(TSource), typeof(TTarget));
        }

        public void Add<TSource, TTarget>(Func<TSource, TTarget, bool> compare, bool replace = true)
            => Add(DeepEqualRuleEntry.Of(compare, null), replace, typeof(TSource), typeof(TTarget));

        private void Add(DeepEqualRuleEntry entry, bool replace, Type source, Type target)
        {
            lock (_lock)
            {
                if (!replace && _rules.ContainsKey((source, target))) return;
                _rules[(source, target)] = entry;
            }
        }

        public void RegisterRule<TSource, TTarget>(DeepEqualRule<TSource, TTarget> rule, bool replace = true)
            => Add(rule, replace);

        public void RegisterRule<TSource, TTarget>(Func<TSource, TTarget, bool> compare, bool replace = true)
            => Add(compare, replace);

        public void RegisterRule(IDeepEqualRule rule, bool replace = true)
        {
            // Store the rule using reflection to get the generic type parameters
            if (rule is null) return;

            var ruleType = rule.GetType();

            // Check if ruleType itself is DeepEqualRule<TSource, TTarget>
            if (ruleType.IsGenericType && ruleType.GetGenericTypeDefinition() == typeof(DeepEqualRule<,>))
            {
                var args = ruleType.GetGenericArguments();
                var method = typeof(DeepEqualRuleContainer)
                    .GetMethod("RegisterRule", [ruleType, typeof(bool)]);
                if (method != null)
                    method.Invoke(this, [rule, replace]);
                return;
            }

            // Find the DeepEqualRule<TSource, TTarget> base type if ruleType is derived from it
            var baseType = ruleType.BaseType;
            while (baseType != null && !baseType.IsGenericType)
                baseType = baseType.BaseType;

            if (baseType?.GetGenericTypeDefinition() == typeof(DeepEqualRule<,>))
            {
                var args = baseType.GetGenericArguments();
                var method = typeof(DeepEqualRuleContainer)
                    .GetMethod("RegisterRule", [baseType, typeof(bool)]);
                if (method != null)
                    method.Invoke(this, [rule, replace]);
            }
        }

        // The type pairs with a rule, for a failure message: "UserEntity → UserDto".
        internal IReadOnlyList<string> Describe()
        {
            lock (_lock)
                return [.. _rules.Keys.Select(k => k.Item1 == k.Item2 ? k.Item1.Name : $"{k.Item1.Name} → {k.Item2.Name}")];
        }

        public bool TryCompare(object? a, object? b, out bool result)
        {
            result = false;
            if (a is null || b is null) return false;
            lock (_lock)
            {
                if (_rules.TryGetValue((a.GetType(), b.GetType()), out var entry))
                { result = entry.Compare(a, b); return true; }
            }
            return false;
        }

        internal DeepEqualRuleEntry? Find(object a, object b)
        {
            lock (_lock) return _rules.TryGetValue((a.GetType(), b.GetType()), out var entry) ? entry : null;
        }

        public void MergeFrom(DeepEqualRuleContainer? other, bool replace = true)
        {
            if (other is null || ReferenceEquals(this, other)) return;

            var snapshot = other.Snapshot();
            lock (_lock)
            {
                foreach (var kv in snapshot)
                {
                    if (!replace && _rules.ContainsKey(kv.Key)) continue;
                    _rules[kv.Key] = kv.Value;
                }
            }
        }

        private Dictionary<(Type, Type), DeepEqualRuleEntry> Snapshot()
        {
            lock (_lock)
            {
                return new Dictionary<(Type, Type), DeepEqualRuleEntry>(_rules);
            }
        }

        /// <summary>Returns a new independent copy.</summary>
        public DeepEqualRuleContainer Clone()
        {
            var copy = new DeepEqualRuleContainer();
            lock (_lock)
                foreach (var kv in _rules)
                    copy._rules[kv.Key] = kv.Value;
            return copy;
        }
    }
}
