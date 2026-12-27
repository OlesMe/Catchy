using System.Linq.Expressions;
using Catchy.Sdk;

namespace Catchy
{
    public interface IDeepEqualRule
    {
        bool AreEqualObjects(object? a, object? b);
    }

    public sealed class CompiledDeepEqualRule<TSource, TTarget>
    {
        private readonly Func<TSource, TTarget, bool> _areEqual;
        private readonly Func<TSource, TTarget, IEnumerable<string>> _differences;

        internal CompiledDeepEqualRule(
            Func<TSource, TTarget, bool> areEqual,
            Func<TSource, TTarget, IEnumerable<string>> differences)
        {
            _areEqual = areEqual;
            _differences = differences;
        }

        public bool AreEqual(TSource actual, TTarget expected) => _areEqual(actual, expected);
        public IEnumerable<string> Differences(TSource actual, TTarget expected) => _differences(actual, expected);
    }

    /// <summary>
    /// How <typeparamref name="TSource"/> and <typeparamref name="TTarget"/> values compare as equivalent.
    /// A rule from <see cref="DeepEqualRule.For{TSource, TTarget}"/> compares members of the same name, and each
    /// <c>Match</c> adds a pair of members with different names or a comparer of their own; a rule from
    /// <see cref="DeepEqualRule.Explicit{TSource, TTarget}"/> compares only its <c>Match</c> pairs.
    /// </summary>
    public sealed class DeepEqualRule<TSource, TTarget> : IDeepEqualRule
    {
        private readonly IReadOnlyList<ProjectionEntry> _projections;
        private readonly IReadOnlyList<string> _excludedProperties;
        private readonly bool _byName;

        // Lazy compile — built once per instance, safe because instances are immutable.
        private readonly Lazy<CompiledDeepEqualRule<TSource, TTarget>> _compiled;

        /// <summary>A rule that compares members of the same name (as <see cref="DeepEqualRule.For{TSource, TTarget}"/>).</summary>
        public DeepEqualRule() : this([], [], byName: true) { }

        internal DeepEqualRule(bool byName) : this([], [], byName) { }

        private DeepEqualRule(IReadOnlyList<ProjectionEntry> projections, IReadOnlyList<string> excluded, bool byName)
        {
            _projections = projections;
            _excludedProperties = excluded;
            _byName = byName;
            _compiled = new(BuildRuleCore);
        }

        /// <summary>Leaves the member out of the comparison by name. Only for rules that compare members by name.</summary>
        public DeepEqualRule<TSource, TTarget> Exclude<TProp>(Expression<Func<TSource, TProp>> expr)
        {
            if (!_byName)
                throw new InvalidOperationException("An explicit rule compares only its Match pairs; there is nothing to exclude.");
            var name = (expr.Body as MemberExpression)?.Member.Name
                ?? throw new ArgumentException("Must be a member expression", nameof(expr));
            return new(_projections, [.. _excludedProperties, name], _byName);
        }

        /// <summary>
        /// Compares a value read from <typeparamref name="TSource"/> with one read from <typeparamref name="TTarget"/>, with
        /// <paramref name="comparer"/> or equality: <c>Match(p => p.FullName, d => d.Name)</c>,
        /// <c>Match(p => p.Name.ToLower(), d => d.Name.ToLower())</c>. In a rule that compares members by name, the members
        /// the two expressions read are compared only here, so members with different names pair up without being
        /// reported as missing.
        /// </summary>
        public DeepEqualRule<TSource, TTarget> Match<TProp>(
            Expression<Func<TSource, TProp>> left,
            Expression<Func<TTarget, TProp>> right,
            IEqualityComparer<TProp>? comparer = null)
        {
            var leftMembers = MembersRead(left);
            var rightMembers = MembersRead(right);
            var leftName = DirectMember(left) ?? left.Body.ToString();
            var rightName = DirectMember(right) ?? right.Body.ToString();
            var name = leftName == rightName ? leftName : $"{leftName} → {rightName}";
            return Add(new ProjectionEntry(name, Box(left.Compile()), Box(right.Compile()), Compare(comparer), leftMembers, rightMembers));
        }

        /// <summary>
        /// Compares two computed values under <paramref name="name"/>. In a rule that compares members by name this is an
        /// extra check: the members a function reads cannot be seen, so they are still compared by name.
        /// </summary>
        public DeepEqualRule<TSource, TTarget> Match<TProp>(
            Func<TSource, TProp> left,
            Func<TTarget, TProp> right,
            string name,
            IEqualityComparer<TProp>? comparer = null)
            => Add(new ProjectionEntry(name, Box(left), Box(right), Compare(comparer), [], []));

        private DeepEqualRule<TSource, TTarget> Add(ProjectionEntry entry)
            => new([.. _projections, entry], _excludedProperties, _byName);

        private static Func<T, object?> Box<T, TProp>(Func<T, TProp> f) => x => f(x);

        private static Func<object?, object?, bool>? Compare<TProp>(IEqualityComparer<TProp>? comparer)
            => comparer is null ? null : (a, b) => a is TProp pa && b is TProp pb ? comparer.Equals(pa, pb) : Equals(a, b);

        // The member read straight off the parameter (x => x.Name), or null for anything computed.
        private static string? DirectMember(LambdaExpression e)
            => e.Body is MemberExpression { Expression: ParameterExpression } m ? m.Member.Name : null;

        // The members of the parameter the expression reads: x => x.First + " " + x.Last reads First and Last.
        private static IReadOnlyList<string> MembersRead(LambdaExpression e)
        {
            var reader = new MemberReader(e.Parameters[0]);
            reader.Visit(e.Body);
            return [.. reader.Members];
        }

        private sealed class MemberReader(ParameterExpression parameter) : ExpressionVisitor
        {
            public HashSet<string> Members { get; } = new(StringComparer.Ordinal);

            protected override Expression VisitMember(MemberExpression node)
            {
                if (node.Expression == parameter) Members.Add(node.Member.Name);
                return base.VisitMember(node);
            }
        }

        /// <summary>
        /// Returns the compiled rule. The result is cached — safe to call repeatedly.
        /// </summary>
        public CompiledDeepEqualRule<TSource, TTarget> GetCompiled() => _compiled.Value;

        private CompiledDeepEqualRule<TSource, TTarget> BuildRuleCore()
        {
            var projections = _projections.ToArray(); // snapshot
            if (!_byName && projections.Length == 0)
                throw new InvalidOperationException(
                    $"The explicit rule for {typeof(TSource).Name} → {typeof(TTarget).Name} has no Match: it would compare nothing.");

            var skipSource = new HashSet<string>(_excludedProperties, StringComparer.Ordinal);
            var skipTarget = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in projections)
            {
                skipSource.UnionWith(p.SourceMembers);
                skipTarget.UnionWith(p.TargetMembers);
            }

            bool Projected(TSource a, TTarget e) => projections.All(p => Same(p, p.Left(a), p.Right(e)));

            IEnumerable<string> ProjectionDiffs(TSource a, TTarget e)
            {
                foreach (var p in projections)
                {
                    var lv = p.Left(a);
                    var rv = p.Right(e);
                    if (!Same(p, lv, rv))
                        yield return $"  {p.Name}: {ValueFormatter.Format(lv)} != {ValueFormatter.Format(rv)}";
                }
            }

            if (!_byName)
                return new CompiledDeepEqualRule<TSource, TTarget>(Projected, (a, e) => ProjectionDiffs(a, e).ToList());

            return new CompiledDeepEqualRule<TSource, TTarget>(
                (a, e) => Projected(a, e) && DeepEqualEngine.AreMembersEqual(a, e, skipSource, skipTarget),
                (a, e) => [.. ProjectionDiffs(a, e), .. DeepEqualEngine.MemberDiffs(a, e, skipSource, skipTarget)]);
        }

        private static bool Same(ProjectionEntry p, object? left, object? right)
            => p.Comparer is not null ? p.Comparer(left, right) : Equals(left, right);

        /// <summary>
        /// Registers this rule in the global registry so that
        /// <see cref="DeepEqualEngine"/> picks it up automatically for all
        /// <c>IsEquivalentTo</c> calls between <typeparamref name="TSource"/>
        /// and <typeparamref name="TTarget"/>.
        ///
        /// <para>
        /// Intended for project-level setup (e.g. in <c>[BeforeTestRun]</c> hooks
        /// or application startup). For per-assertion overrides use the rule
        /// directly: <c>.IsEquivalentTo(expected).With(rule)</c>.
        /// </para>
        ///
        /// <para>
        /// Throws <see cref="InvalidOperationException"/> if a rule is already registered,
        /// helping catch accidental double-registration in tests that forget cleanup.
        /// </para>
        /// </summary>
        public DeepEqualRule<TSource, TTarget> Register()
        {
            if (DeepEqualRuleRegistry.HasRule<TSource, TTarget>())
                throw new InvalidOperationException(
                    $"Rule for ({typeof(TSource).Name} → {typeof(TTarget).Name}) already registered. " +
                    "Register once in BeforeTestRun. For per-test overrides use .IsEquivalentTo(expected).With(rule).");

            DeepEqualRuleRegistry.Register(_compiled.Value);
            return this;
        }

        bool IDeepEqualRule.AreEqualObjects(object? a, object? b)
            => a is TSource src && b is TTarget tgt && _compiled.Value.AreEqual(src, tgt);

        private sealed record ProjectionEntry(
            string Name,
            Func<TSource, object?> Left,
            Func<TTarget, object?> Right,
            Func<object?, object?, bool>? Comparer,
            IReadOnlyList<string> SourceMembers,
            IReadOnlyList<string> TargetMembers);
    }

    public static class DeepEqualRule
    {
        /// <summary>A rule for <typeparamref name="T"/> that compares members by name; <c>Match</c> adds comparers of its own.</summary>
        public static DeepEqualRule<T, T> For<[ComparedByMembers] T>() => new(byName: true);

        /// <summary>
        /// A rule that compares members of the same name; <c>Match</c> pairs members with different names or gives a
        /// member pair a comparer of its own, and <c>Exclude</c> leaves members out.
        /// </summary>
        public static DeepEqualRule<TSource, TTarget> For<[ComparedByMembers] TSource, [ComparedByMembers] TTarget>() => new(byName: true);

        /// <summary>A rule that compares only its <c>Match</c> pairs, with no reflection over the members.</summary>
        public static DeepEqualRule<TSource, TTarget> Explicit<TSource, TTarget>() => new(byName: false);
    }
}
