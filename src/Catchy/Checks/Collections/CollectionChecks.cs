namespace Catchy.Sdk
{
    public static class CollectionChecks
    {
        static string Fmt(object? v, string? e = null) => ExprFormat.Inline(v, e);
        static string FmtItems<T>(IEnumerable<T> items, int max = 10)
        {
            var parts = new List<string>(); int count = 0;
            foreach (var x in items) { if (count++ >= max) { parts.Add("…"); break; } parts.Add(ValueFormatter.Format(x)); }
            return string.Join(", ", parts);
        }
        // What the collection held, for a count that did not match: the count alone does not say which items were there.
        static string Seen<T>(IEnumerable<T> items) => $": [{FmtItems(items)}]";
        static EqualityComparer<T> Eq<T>() => EqualityComparer<T>.Default;

        // An equivalence failure: what the collection held and, item by item, what was missing and what was extra.
        static string NotEquivalent<T>(IEnumerable<T> actual, IEnumerable<T> expected, Func<T, T, bool> equal, string suffix = "")
        {
            var (extra, missing) = DeepEqualEngine.Unmatched(actual, expected, equal);
            var sb = new System.Text.StringBuilder(
                $"Expected collection to be equivalent to [{FmtItems(expected)}]{suffix}, but was [{FmtItems(actual)}]");
            if (missing.Count > 0) sb.Append($"\n  missing: [{FmtItems(missing)}]");
            if (extra.Count > 0) sb.Append($"\n  extra:   [{FmtItems(extra)}]");
            return sb.ToString();
        }

        public static CheckOperation IsEmpty<T>(IEnumerable<T>? actual, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is not null && !actual.Any(),
                () => actual is null ? "Expected a collection, but was null" : $"Expected empty collection, but had {actual.Count()} item(s){Seen(actual)}",
                isSkipped);

        public static CheckOperation IsNotEmpty<T>(IEnumerable<T>? actual, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is not null && actual.Any(),
                () => actual is null ? "Expected a collection, but was null" : "Expected non-empty collection, but was empty",
                isSkipped);

        public static CheckOperation HasCount<T>(IEnumerable<T>? actual, int expected, bool isSkipped)
            => CheckOperation.Sync(
                () => actual?.Count() == expected,
                () => actual is null ? "Expected a collection, but was null" : $"Expected {expected} item(s), but had {actual.Count()}{Seen(actual)}",
                isSkipped);

        public static CheckOperation HasCountGreaterThan<T>(IEnumerable<T>? actual, int count, bool isSkipped)
            => CheckOperation.Sync(
                () => actual?.Count() > count,
                () => actual is null ? "Expected a collection, but was null" : $"Expected count > {count}, but was {actual.Count()}{Seen(actual)}",
                isSkipped);

        public static CheckOperation HasCountLessThan<T>(IEnumerable<T>? actual, int count, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is not null && actual.Count() < count,
                () => actual is null ? "Expected a collection, but was null" : $"Expected count < {count}, but was {actual.Count()}{Seen(actual)}",
                isSkipped);

        public static CheckOperation HasCountAtLeast<T>(IEnumerable<T>? actual, int min, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is not null && actual.Count() >= min,
                () => actual is null ? "Expected a collection, but was null"
                    : $"Expected count at least {min}, but was {actual.Count()}{Seen(actual)}",
                isSkipped);

        public static CheckOperation HasCountAtMost<T>(IEnumerable<T>? actual, int max, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is not null && actual.Count() <= max,
                () => actual is null ? "Expected a collection, but was null"
                    : $"Expected count at most {max}, but was {actual.Count()}{Seen(actual)}",
                isSkipped);

        public static CheckOperation HasCountInRange<T>(IEnumerable<T>? actual, int min, int max,
            string? minExpr, string? maxExpr, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is { } c && c.Count() >= min && c.Count() <= max,
                () => actual is null ? "Expected a collection, but was null"
                    : $"Expected count in [{ExprFormat.Inline(min, minExpr)}, {ExprFormat.Inline(max, maxExpr)}], but was {actual.Count()}{Seen(actual)}",
                isSkipped);

        public static CheckOperation HasCountGreaterThanOrEqualTo<T>(IEnumerable<T>? actual, int min,
            string? expr, bool isSkipped)
            => CheckOperation.Sync(
                () => actual?.Count() >= min,
                () => actual is null ? "Expected a collection, but was null"
                    : $"Expected count >= {ExprFormat.Inline(min, expr)}, but was {actual.Count()}{Seen(actual)}",
                isSkipped);

        public static CheckOperation HasCountLessThanOrEqualTo<T>(IEnumerable<T>? actual, int max,
            string? expr, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is not null && actual.Count() <= max,
                () => actual is null ? "Expected a collection, but was null"
                    : $"Expected count <= {ExprFormat.Inline(max, expr)}, but was {actual.Count()}{Seen(actual)}",
                isSkipped);

        public static CheckOperation HasSameCountAs<T>(IEnumerable<T>? actual, int otherCount, bool isSkipped)
            => CheckOperation.Sync(
                () => actual?.Count() == otherCount,
                () => actual is null ? "Expected a collection, but was null"
                    : $"Expected count to equal {otherCount}, but was {actual.Count()}{Seen(actual)}",
                isSkipped);
        // A check that finds an item and puts it into `box`. The collection is read when the check runs, never while the
        // chain is built, so asynchronously provided and projected values work, and a skipped chain reads nothing.
        private static CheckOperation Capture<T>(IEnumerable<T>? actual, AssertionResult<T> box,
            Func<IReadOnlyList<T>, (bool found, T item)> find, Func<IReadOnlyList<T>, string> failure, bool isSkipped)
        {
            IReadOnlyList<T>? list = null;
            return CheckOperation.Sync(
                () =>
                {
                    list = actual as IReadOnlyList<T> ?? actual?.ToList();
                    if (list is null) return false;
                    var (found, item) = find(list);
                    if (found) box.Set(item);
                    return found;
                },
                () => list is null ? "Expected a collection, but was null" : failure(list),
                isSkipped);
        }

        public static CheckOperation HasSingleItem<T>(IEnumerable<T>? actual, AssertionResult<T> box, bool isSkipped)
            => Capture(actual, box, l => l.Count == 1 ? (true, l[0]) : (false, default!),
                l => $"Expected exactly one item, but had {l.Count}{Seen(l)}", isSkipped);

        public static CheckOperation HasItemAt<T>(IEnumerable<T>? actual, int index, AssertionResult<T> box,
            Func<int, string> failure, bool isSkipped)
            => Capture(actual, box, l => index >= 0 && index < l.Count ? (true, l[index]) : (false, default!),
                l => failure(l.Count), isSkipped);

        public static CheckOperation HasFirst<T>(IEnumerable<T>? actual, AssertionResult<T> box, bool isSkipped)
            => Capture(actual, box, l => l.Count > 0 ? (true, l[0]) : (false, default!),
                _ => "Expected non-empty collection", isSkipped);

        public static CheckOperation HasLast<T>(IEnumerable<T>? actual, AssertionResult<T> box, bool isSkipped)
            => Capture(actual, box, l => l.Count > 0 ? (true, l[l.Count - 1]) : (false, default!),
                _ => "Expected non-empty collection", isSkipped);

        public static CheckOperation ContainsMatch<T>(IEnumerable<T>? actual, Func<T, bool> predicate, AssertionResult<T> box,
            string? predicateExpr, bool isSkipped)
            => Capture(actual, box,
                l =>
                {
                    foreach (var candidate in l)
                        if (predicate(candidate)) return (true, candidate);
                    return (false, default!);
                },
                l => $"Expected collection to contain an item matching: {predicateExpr ?? "<predicate>"}{Seen(l)}",
                isSkipped);

        public static CheckOperation Contains<T>(IEnumerable<T>? actual, T expected, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is not null && actual.Any(x => Eq<T>().Equals(x, expected)),
                () => actual is null ? "Expected a collection, but was null" : $"Expected collection to contain {Fmt(expected)}",
                isSkipped);

        public static CheckOperation DoesNotContain<T>(IEnumerable<T>? actual, T item, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is null || !actual.Any(x => Eq<T>().Equals(x, item)),
                () => $"Expected collection not to contain {Fmt(item)}",
                isSkipped);

        public static CheckOperation ContainsAll<T>(IEnumerable<T>? actual, IEnumerable<T> expected, bool isSkipped)
        {
            var expList = expected is IEnumerable<T> r ? r : [.. expected];
            return CheckOperation.Sync(
                () => actual is not null && expList.All(e => actual.Any(x => Eq<T>().Equals(x, e))),
                () =>
                {
                    if (actual is null) return "Expected a collection, but was null";
                    var missing = expList.Where(e => !actual.Any(x => Eq<T>().Equals(x, e))).ToList();
                    return $"Expected collection to contain all of [{FmtItems(expList)}], missing: [{FmtItems(missing)}]";
                },
                isSkipped);
        }

        public static CheckOperation ContainsAny<T>(IEnumerable<T>? actual, IEnumerable<T> expected, bool isSkipped)
        {
            var expList = expected is IEnumerable<T> r ? r : [.. expected];
            return CheckOperation.Sync(
                () => actual is not null && expList.Any(e => actual.Any(x => Eq<T>().Equals(x, e))),
                () => actual is null ? "Expected a collection, but was null" : $"Expected collection to contain any of [{FmtItems(expList)}]",
                isSkipped);
        }

        // Options and rules are read when the check runs: a trailing With(...) sets them after the check is built.
        public static CheckOperation ContainsEquivalentOf<T>(IEnumerable<T>? actual, T item,
            Func<EqualsOptions> getOptions, Func<DeepEqualRuleContainer?> getLocalRules, string? expr, bool isSkipped)
            => CheckOperation.Sync(
                () => actual?.Any(x => DeepEqualEngine.AreEqualObjects(x, item, getOptions(), getLocalRules())) == true,
                () => actual is null ? "Expected a collection, but was null"
                    : NoEquivalent(actual, item, getOptions(), getLocalRules(), expr),
                isSkipped);

        // The item with the fewest differences is shown with them: usually the one that was meant.
        static string NoEquivalent<T>(IEnumerable<T> actual, T item, EqualsOptions opts, DeepEqualRuleContainer? localRules, string? expr)
        {
            var sb = new System.Text.StringBuilder(
                $"Expected collection to contain an item equivalent to {ExprFormat.Inline(item, expr)}, but was [{FmtItems(actual)}]");
            var closest = actual
                .Select((x, i) => (Index: i, Diffs: DeepEqualEngine.GetDiffs(x, item, opts, localRules).ToList()))
                .Where(c => c.Diffs.Count > 0)
                .OrderBy(c => c.Diffs.Count)
                .FirstOrDefault();
            if (closest.Diffs is { Count: > 0 })
                sb.Append($"\n  closest is [{closest.Index}]:\n  {string.Join("\n  ", closest.Diffs)}");
            return sb.Append(DeepEqualEngine.DescribeComparison(opts, localRules)).ToString();
        }

        public static CheckOperation HasDistinctItems<T>(IEnumerable<T>? actual, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is not null && actual.Distinct().Count() == actual.Count(),
                () => actual is null ? "Expected a collection, but was null" : "Expected collection to have distinct items",
                isSkipped);

        public static CheckOperation HasDistinctItemsBy<T, TKey>(IEnumerable<T>? actual,
            Func<T, TKey> keySelector, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is not null && actual.Select(keySelector).Distinct().Count() == actual.Count(),
                () => actual is null ? "Expected a collection, but was null"
                    : "Expected collection to have distinct items by key, but found duplicates",
                isSkipped);
        public static CheckOperation HasNullItems<T>(IEnumerable<T>? actual, bool isSkipped)
            => CheckOperation.Sync(
                () => actual?.Any(x => x is null) == true,
                () => actual is null ? "Expected a collection, but was null"
                    : "Expected collection to contain at least one null item",
                isSkipped);

        public static CheckOperation HasNoNullItems<T>(IEnumerable<T>? actual, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is { } col && col.All(x => x is not null),
                () => actual is null ? "Expected a collection, but was null"
                    : "Expected collection to contain no null items, but found at least one",
                isSkipped);

        public static CheckOperation IntersectsWith<T>(IEnumerable<T>? actual, IEnumerable<T> other, bool isSkipped)
            => CheckOperation.Sync(
                () => actual?.Any(x => other.Any(o => Eq<T>().Equals(x, o))) == true,
                () => actual is null ? "Expected a collection, but was null"
                    : "Expected collections to intersect, but no common elements found",
                isSkipped);

        public static CheckOperation ContainsItemsAssignableTo<T, TTarget>(IEnumerable<T>? actual, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is not null && !actual.Any(x => x is not null && x is not TTarget),
                () =>
                {
                    if (actual is null) return "Expected a collection, but was null";
                    var wrong = actual
                        .Select((x, i) => (x, i))
                        .Where(t => t.x is not null && t.x is not TTarget)
                        .Take(5)
                        .Select(t => $"[{t.i}] {ValueFormatter.Format(t.x)}")
                        .ToList();
                    return $"Expected all items to be assignable to {TypeHelper.FriendlyName(typeof(TTarget))}, " +
                           $"but some were not: {string.Join(", ", wrong)}";
                },
                isSkipped);

        public static CheckOperation IsOrderedBy<T, TKey>(IEnumerable<T>? actual,
            Func<T, TKey> keySelector, bool isSkipped)
            => CheckOperation.Sync(
                () =>
                {
                    if (actual is null) return false;
                    if (actual.Count() <= 1) return true;
                    var cmp = Comparer<TKey>.Default;
                    for (int i = 1; i < actual.Count(); i++)
                        if (cmp.Compare(keySelector(actual.ElementAt(i - 1)), keySelector(actual.ElementAt(i))) > 0) return false;
                    return true;
                },
                () => actual is null ? "Expected a collection, but was null"
                    : "Expected collection to be ordered ascending by key",
                isSkipped);

        public static CheckOperation IsOrderedDescendingBy<T, TKey>(IEnumerable<T>? actual,
            Func<T, TKey> keySelector, bool isSkipped)
            => CheckOperation.Sync(
                () =>
                {
                    if (actual is null) return false;
                    if (actual.Count() <= 1) return true;
                    var cmp = Comparer<TKey>.Default;
                    for (int i = 1; i < actual.Count(); i++)
                        if (cmp.Compare(keySelector(actual.ElementAt(i - 1)), keySelector(actual.ElementAt(i))) < 0) return false;
                    return true;
                },
                () => actual is null ? "Expected a collection, but was null"
                    : "Expected collection to be ordered descending by key",
                isSkipped);

        // An inspector fails by throwing: a Catchy assertion it awaits or any other exception, such as a test
        // framework's own assertion. The failures are kept from the run for the message, so inspectors run once.
        public static CheckOperation SatisfyRespectively<T>(IEnumerable<T>? actual,
            Func<T, Task>[] inspectors, bool isSkipped)
        {
            List<string> failures = [];
            List<T> items = [];
            return CheckOperation.Async(
                async () =>
                {
                    failures = [];
                    if (actual is null) return false;
                    items = [.. actual];
                    if (items.Count != inspectors.Length) return false;
                    for (int i = 0; i < items.Count; i++)
                        if (await Inspect(inspectors[i], items[i]).ConfigureAwait(false) is { } failure)
                            failures.Add($"  [{i}] {failure}");
                    return failures.Count == 0;
                },
                () => NotOnePerInspector(actual, items, inspectors.Length)
                    ?? $"Expected each item to satisfy its inspector, but {failures.Count} did not:\n{string.Join("\n", failures)}",
                isSkipped);
        }

        // Each inspector is run against every item, then items are paired with inspectors so that every inspector has
        // an item of its own that satisfies it.
        public static CheckOperation SatisfyInAnyOrder<T>(IEnumerable<T>? actual,
            Func<T, Task>[] inspectors, bool isSkipped)
        {
            List<T> items = [];
            string?[,] results = new string?[0, 0];
            int[] itemOf = [];
            return CheckOperation.Async(
                async () =>
                {
                    if (actual is null) return false;
                    items = [.. actual];
                    if (items.Count != inspectors.Length) return false;
                    results = new string?[inspectors.Length, items.Count];
                    for (int i = 0; i < inspectors.Length; i++)
                        for (int j = 0; j < items.Count; j++)
                            results[i, j] = await Inspect(inspectors[i], items[j]).ConfigureAwait(false);
                    itemOf = Pair(inspectors.Length, items.Count, (i, j) => results[i, j] is null);
                    return itemOf.All(j => j >= 0);
                },
                () => NotOnePerInspector(actual, items, inspectors.Length) ?? Unsatisfied(items, results, itemOf),
                isSkipped);
        }

        static string? NotOnePerInspector<T>(IEnumerable<T>? actual, List<T> items, int inspectors)
        {
            if (actual is null) return "Expected a collection, but was null";
            return items.Count == inspectors ? null
                : $"Expected {inspectors} item(s), one per inspector, but had {items.Count}{Seen(items)}";
        }

        static string Unsatisfied<T>(List<T> items, string?[,] results, int[] itemOf)
        {
            var sb = new System.Text.StringBuilder(
                $"Expected each inspector to be satisfied by an item of its own, in any order, but was [{FmtItems(items)}]");
            for (int i = 0; i < itemOf.Length; i++)
            {
                if (itemOf[i] >= 0) continue;
                var satisfiedBy = Enumerable.Range(0, items.Count).Where(j => results[i, j] is null).ToList();
                if (satisfiedBy.Count > 0)
                {
                    sb.Append($"\n  inspector [{i}] is satisfied only by item(s) [{string.Join(", ", satisfiedBy)}], each needed by another inspector");
                    continue;
                }
                sb.Append($"\n  inspector [{i}] is satisfied by no item:");
                for (int j = 0; j < items.Count; j++)
                    sb.Append($"\n    [{j}] {results[i, j]!.Replace("\n", "\n    ")}");
            }
            return sb.ToString();
        }

        // A maximum pairing of inspectors with items (augmenting paths): itemOf[i] is inspector i's item, or -1.
        static int[] Pair(int inspectors, int items, Func<int, int, bool> fits)
        {
            var itemOf = Enumerable.Repeat(-1, inspectors).ToArray();
            var inspectorOf = Enumerable.Repeat(-1, items).ToArray();
            bool Augment(int i, bool[] seen)
            {
                for (int j = 0; j < items; j++)
                {
                    if (!fits(i, j) || seen[j]) continue;
                    seen[j] = true;
                    if (inspectorOf[j] < 0 || Augment(inspectorOf[j], seen))
                    {
                        itemOf[i] = j;
                        inspectorOf[j] = i;
                        return true;
                    }
                }
                return false;
            }
            for (int i = 0; i < inspectors; i++) Augment(i, new bool[items]);
            return itemOf;
        }

        static async Task<string?> Inspect<T>(Func<T, Task> inspector, T item)
        {
            try
            {
                await inspector(item).ConfigureAwait(false);
                return null;
            }
            catch (AssertionException ex) { return ex.Body ?? ex.Message; }
            catch (Exception ex) when (ex is not OperationCanceledException) { return ex.Message; }
        }

        public static CheckOperation AllSatisfy<T>(
            IEnumerable<T>? actual, Func<T, bool> predicate,
            bool isSkipped, int parallelThreshold = int.MaxValue, string? predicateExpr = null)
        {
            string failMsg() => actual is null
                ? "Expected a collection, but was null"
                : $"Expected all items to satisfy: {predicateExpr ?? "<predicate>"}";

            if (actual is not null && actual.Count() >= parallelThreshold)
                return CheckOperation.Async(async () =>
                {
                    var results = await Task.WhenAll(actual.Select(item => Task.Run(() => predicate(item))))
                        .ConfigureAwait(false);
                    return results.All(r => r);
                }, failMsg, isSkipped);

            return CheckOperation.Sync(() => actual is not null && actual.All(predicate), failMsg, isSkipped);
        }

        public static CheckOperation AnySatisfy<T>(
            IEnumerable<T>? actual, Func<T, bool> predicate,
            bool isSkipped, int parallelThreshold = int.MaxValue, string? predicateExpr = null)
        {
            string failMsg() => actual is null
                ? "Expected a collection, but was null"
                : $"Expected at least one item to satisfy: {predicateExpr ?? "<predicate>"}";

            if (actual is not null && actual.Count() >= parallelThreshold)
                return CheckOperation.Async(async () =>
                {
                    var results = await Task.WhenAll(actual.Select(item => Task.Run(() => predicate(item))))
                        .ConfigureAwait(false);
                    return results.Any(r => r);
                }, failMsg, isSkipped);

            return CheckOperation.Sync(() => actual is not null && actual.Any(predicate), failMsg, isSkipped);
        }

        public static CheckOperation NoneSatisfy<T>(
            IEnumerable<T>? actual, Func<T, bool> predicate,
            bool isSkipped, int parallelThreshold = int.MaxValue, string? predicateExpr = null)
        {
            var failMsg = () => actual is null
                ? "Expected a collection, but was null"
                : $"Expected no items to satisfy: {predicateExpr ?? "<predicate>"}";

            if (actual is not null && actual.Count() >= parallelThreshold)
                return CheckOperation.Async(async () =>
                {
                    var results = await Task.WhenAll(actual.Select(item => Task.Run(() => predicate(item))))
                        .ConfigureAwait(false);
                    return results.All(r => !r);
                }, failMsg, isSkipped);

            return CheckOperation.Sync(() => actual is not null && !actual.Any(predicate), failMsg, isSkipped);
        }

        public static CheckOperation IsEquivalentTo<T>(IEnumerable<T>? actual, IEnumerable<T> expected, bool isSkipped)
            => IsEquivalentTo(
                actual,
                expected,
                () => new EqualsOptions(),
                () => null,
                isSkipped);

        public static CheckOperation IsEquivalentTo<T>(
            IEnumerable<T>? actual,
            IEnumerable<T> expected,
            Func<EqualsOptions> getOptions,
            Func<DeepEqualRuleContainer?> getLocalRules,
            bool isSkipped)
        {
            var expList = expected is IEnumerable<T> r ? r : [.. expected];
            return CheckOperation.Sync(
                () =>
                {
                    if (actual is null || actual.Count() != expList.Count()) return false;
                    var opts = getOptions();
                    var localRules = getLocalRules();
                    var rem = new List<T>(expList);
                    foreach (var x in actual)
                    {
                        int idx = rem.FindIndex(e => DeepEqualEngine.AreEqualObjects(x, e, opts, localRules));
                        if (idx < 0) return false;
                        rem.RemoveAt(idx);
                    }
                    return rem.Count == 0;
                },
                () =>
                {
                    if (actual is null) return "Expected a collection, but was null";
                    var opts = getOptions();
                    var localRules = getLocalRules();
                    return NotEquivalent(actual, expList, (x, e) => DeepEqualEngine.AreEqualObjects(x, e, opts, localRules))
                        + DeepEqualEngine.DescribeComparison(opts, localRules);
                },
                isSkipped);
        }

        public static CheckOperation IsNotEquivalentTo<T>(
            IEnumerable<T>? actual,
            IEnumerable<T> expected,
            Func<EqualsOptions> getOptions,
            Func<DeepEqualRuleContainer?> getLocalRules,
            bool isSkipped)
        {
            var expList = expected is IEnumerable<T> r ? r : [.. expected];
            return CheckOperation.Sync(
                () =>
                {
                    if (actual is null) return expList.Any();
                    if (actual.Count() != expList.Count()) return true;
                    var opts = getOptions();
                    var localRules = getLocalRules();
                    var rem = new List<T>(expList);
                    foreach (var x in actual)
                    {
                        int idx = rem.FindIndex(e => DeepEqualEngine.AreEqualObjects(x, e, opts, localRules));
                        if (idx < 0) return true;
                        rem.RemoveAt(idx);
                    }
                    return rem.Count != 0;
                },
                () => $"Expected collection not to be equivalent to [{FmtItems(expList)}], but it was"
                    + DeepEqualEngine.DescribeComparison(getOptions(), getLocalRules()),
                isSkipped);
        }

        public static CheckOperation IsEquivalentToWithRule<T>(IEnumerable<T>? actual, IEnumerable<T> expList,
            IDeepEqualRule rule, bool isSkipped)
            => CheckOperation.Sync(
                () =>
                {
                    if (actual is null || actual.Count() != expList.Count()) return false;
                    var rem = new List<T>(expList);
                    foreach (var x in actual)
                    {
                        int idx = rem.FindIndex(e => rule.AreEqualObjects(x, e));
                        if (idx < 0) return false;
                        rem.RemoveAt(idx);
                    }
                    return rem.Count == 0;
                },
                () => actual is null ? "Expected a collection, but was null" : NotEquivalent(actual, expList, (x, e) => rule.AreEqualObjects(x, e), " (by rule)"),
                isSkipped);

        public static CheckOperation IsSequenceEqualTo<T>(IEnumerable<T>? actual, IEnumerable<T> expected, bool isSkipped)
        {
            var expList = expected is IEnumerable<T> r ? r : expected.ToList();
            return CheckOperation.Sync(
                () => actual is not null && actual.Count() == expList.Count()
                    && !actual.Where((x, i) => !Eq<T>().Equals(x, expList.ElementAt(i))).Any(),
                () =>
                {
                    if (actual is null) return "Expected a collection, but was null";
                    var list = actual.ToList();
                    var exp = expList.ToList();
                    int at = 0;
                    while (at < list.Count && at < exp.Count && Eq<T>().Equals(list[at], exp[at])) at++;
                    var where = at < list.Count && at < exp.Count
                        ? $"\n  first difference at [{at}]: {Fmt(list[at])} != {Fmt(exp[at])}"
                        : $"\n  {list.Count} item(s), expected {exp.Count}";
                    return $"Expected collection to equal [{FmtItems(exp)}] (same order), but was [{FmtItems(list)}]{where}";
                },
                isSkipped);
        }

        public static bool IsOrderedCheck<T>(IEnumerable<T>? actual, IOrderingRule<T>? rule)
        {
            if (actual is null || actual.Count() <= 1) return actual is not null;

            var hasViolation = Enumerable.Range(1, actual.Count() - 1).Any(i =>
            {
                int cmp = rule is not null
                    ? rule.Compare(actual.ElementAt(i - 1), actual.ElementAt(i))
                    : Comparer<T>.Default.Compare(actual.ElementAt(i - 1), actual.ElementAt(i));
                return cmp > 0;
            });

            return !hasViolation;
        }

        public static CheckOperation IsOrdered<T>(IEnumerable<T>? actual, IOrderingRule<T>? rule, bool isSkipped)
            => CheckOperation.Sync(
                () => IsOrderedCheck(actual, rule ?? OrderingRuleRegistry.GetOrDefault<T>()),
                () =>
                {
                    var label = GetExpectedOrderLabel(rule ?? OrderingRuleRegistry.GetOrDefault<T>());
                    return actual is null ? "Expected a collection, but was null" : $"Expected collection to be ordered in {label}";
                },
                isSkipped);

        public static CheckOperation IsOrderedDescending<T>(IEnumerable<T>? actual, IOrderingRule<T>? rule, bool isSkipped)
        {
            var effectiveRule = rule ?? OrderingRuleRegistry.GetOrDefault<T>();
            return CheckOperation.Sync(
                () =>
                {
                    if (actual is null) return false;
                    if (actual.Count() <= 1) return true;
                    return !Enumerable.Range(1, actual.Count() - 1).Any(i =>
                    {
                        int cmp = effectiveRule is not null
                            ? effectiveRule.Compare(actual.ElementAt(i - 1), actual.ElementAt(i))
                            : Comparer<T>.Default.Compare(actual.ElementAt(i - 1), actual.ElementAt(i));
                        return cmp < 0;
                    });
                },
                () => actual is null ? "Expected a collection, but was null" : "Expected collection to be ordered descending",
                isSkipped);
        }

        // Lazy overloads that resolve the rule at execution time to support cascade lookup and trailing modifiers
        public static CheckOperation IsOrdered<T>(IEnumerable<T>? actual, Func<IOrderingRule<T>?> ruleResolver, bool isSkipped)
        {
            IOrderingRule<T>? resolvedRule = null;
            return CheckOperation.Sync(
                () =>
                {
                    resolvedRule = ruleResolver() ?? OrderingRuleRegistry.GetOrDefault<T>();
                    return IsOrderedCheck(actual, resolvedRule);
                },
                () =>
                {
                    var label = GetExpectedOrderLabel(resolvedRule ?? ruleResolver() ?? OrderingRuleRegistry.GetOrDefault<T>());
                    return actual is null
                        ? "Expected a collection, but was null"
                        : $"Expected collection to be ordered in {label}";
                },
                isSkipped);
        }

        public static CheckOperation IsOrderedDescending<T>(IEnumerable<T>? actual, Func<IOrderingRule<T>?> ruleResolver, bool isSkipped)
        {
            return CheckOperation.Sync(
                () =>
                {
                    if (actual is null) return false;
                    if (actual.Count() <= 1) return true;
                    var effectiveRule = ruleResolver() ?? OrderingRuleRegistry.GetOrDefault<T>();
                    return !Enumerable.Range(1, actual.Count() - 1).Any(i =>
                    {
                        int cmp = effectiveRule is not null
                            ? effectiveRule.Compare(actual.ElementAt(i - 1), actual.ElementAt(i))
                            : Comparer<T>.Default.Compare(actual.ElementAt(i - 1), actual.ElementAt(i));
                        return cmp < 0;
                    });
                },
                () => actual is null ? "Expected a collection, but was null" : "Expected collection to be ordered descending",
                isSkipped);
        }

        private static string GetExpectedOrderLabel<T>(IOrderingRule<T>? rule)
        {
            if (rule is IOrderingDirectionProvider provider)
            {
                return provider.Direction switch
                {
                    OrderingDirection.Ascending => "ascending",
                    OrderingDirection.Descending => "descending",
                    _ => "specified order"
                };
            }

            return "ascending";
        }

        public static CheckOperation IsSubsetOf<T>(IEnumerable<T>? actual, IEnumerable<T> superset, bool isSkipped)
        {
            var superList = superset is IEnumerable<T> r ? r : superset.ToList();
            return CheckOperation.Sync(
                () => actual is not null && actual.All(x => superList.Any(s => Eq<T>().Equals(x, s))),
                () => actual is null ? "Expected a collection, but was null" : "Expected collection to be a subset",
                isSkipped);
        }

        public static CheckOperation IsSupersetOf<T>(IEnumerable<T>? actual, IEnumerable<T> subset, bool isSkipped)
        {
            var subList = subset is IEnumerable<T> r ? r : [.. subset];
            return CheckOperation.Sync(
                () => actual is not null && subList.All(s => actual.Any(x => Eq<T>().Equals(x, s))),
                () => actual is null ? "Expected a collection, but was null" : "Expected collection to be a superset",
                isSkipped);
        }

        public static CheckOperation IsNull<T>(IEnumerable<T>? actual, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is null,
                () => $"Expected null, but was {ValueFormatter.Format(actual)}",
                isSkipped);

        public static CheckOperation IsNotNull<T>(IEnumerable<T>? actual, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is not null,
                () => "Expected a collection, but was null",
                isSkipped, guard: true);

        public static CheckOperation ContainsInOrder<T>(IEnumerable<T>? actual, IEnumerable<T> expList, bool isSkipped)
            => CheckOperation.Sync(
                () =>
                {
                    if (actual is null) return false;
                    int ei = 0;
                    foreach (var item in actual)
                    {
                        if (ei >= expList.Count()) break;
                        if (Eq<T>().Equals(item, expList.ElementAt(ei))) ei++;
                    }
                    return ei == expList.Count();
                },
                () => actual is null ? "Expected a collection, but was null"
                    : $"Expected collection to contain [{FmtItems(expList)}] in order",
                isSkipped);

        public static CheckOperation ContainsNone<T>(IEnumerable<T>? actual, IEnumerable<T> unexpected, bool isSkipped, string? expr = null)
            => CheckOperation.Sync(
                () => actual is not null && !unexpected.Any(u => actual.Any(x => Eq<T>().Equals(x, u))),
                () =>
                {
                    if (actual is null) return "Expected a collection, but was null";
                    var found = unexpected.Where(u => actual.Any(x => Eq<T>().Equals(x, u))).ToList();
                    return $"Expected collection to contain none of the items, but found: [{string.Join(", ", found.Select(v => ValueFormatter.Format(v)))}]";
                },
                isSkipped);

        public static CheckOperation ContainsExactly<T>(IEnumerable<T>? actual, IEnumerable<T> expected, bool isSkipped)
            => CheckOperation.Sync(
                () =>
                {
                    if (actual is null || actual.Count() != expected.Count()) return false;
                    var remaining = new List<T>(expected);
                    foreach (var x in actual)
                    {
                        int idx = remaining.FindIndex(e => Eq<T>().Equals(x, e));
                        if (idx < 0) return false;
                        remaining.RemoveAt(idx);
                    }
                    return remaining.Count == 0;
                },
                () =>
                {
                    if (actual is null) return "Expected a collection, but was null";
                    var extra = actual.Where(x => !expected.Any(e => Eq<T>().Equals(x, e))).ToList();
                    var missing = expected.Where(e => !actual.Any(x => Eq<T>().Equals(x, e))).ToList();
                    var parts = new List<string>();
                    if (actual.Count() != expected.Count()) parts.Add($"count was {actual.Count()} (expected {expected.Count()})");
                    if (missing.Count > 0) parts.Add($"missing: [{string.Join(", ", missing.Select(v => ValueFormatter.Format(v)))}]");
                    if (extra.Count > 0) parts.Add($"unexpected: [{string.Join(", ", extra.Select(v => ValueFormatter.Format(v)))}]");
                    return $"Expected collection to contain exactly these items, but {string.Join("; ", parts)}";
                },
                isSkipped);
    }

    public static class CollectionExtensions
    {
        public static bool HasKey<K, V>(this IEnumerable<KeyValuePair<K, V>> d, K key)
            => d.Any(kv => EqualityComparer<K>.Default.Equals(kv.Key, key));

        public static bool TryGetValue<K, V>(this IEnumerable<KeyValuePair<K, V>> d, K key, out V? value)
        {
            foreach (var kv in d)
            {
                if (EqualityComparer<K>.Default.Equals(kv.Key, key))
                { value = kv.Value; return true; }
            }
            value = default;
            return false;
        }
    }
}
