namespace Catchy.Sdk
{
    public sealed class CheckOperation
    {
        public Func<bool>? PassesSync { get; }
        public Func<Task<bool>>? PassesAsync { get; }
        public Func<string> FailBody { get; }
        public bool IsSkipped { get; }

        /// <summary>The value under test, reported to hooks as <see cref="AssertionInfo.Actual"/>.</summary>
        public object? ActualObject { get; }

        /// <summary>The value the check compares against, reported to hooks as <see cref="AssertionInfo.Expected"/>.</summary>
        public object? ExpectedObject { get; }

        /// <summary>
        /// A precondition for the checks after it in the same chain (not null, of the right type). When it fails in
        /// soft mode, the rest of the chain is skipped instead of failing again for the same reason.
        /// </summary>
        public bool IsGuard { get; private init; }

        public Func<(string label, object? value, string? expr)[]>? HintsFactory { get; }
        /// <summary>
        /// Optional. When non-null and returns a non-empty list, ThrowAsync wraps the
        /// result in <see cref="AggregateAssertionException"/> instead of plain
        /// <see cref="AssertionException"/>, making inner failures enumerable on catch.
        /// </summary>
        public Func<IReadOnlyList<AssertionException>?>? InnerExceptionsFactory { get; }
        public bool IsAsync => PassesAsync is not null;

        /// <summary>The failure message, built in the invariant culture (see <see cref="MessageCulture"/>).</summary>
        public string FailBecause() => MessageCulture.Invariant(FailBody);

        private CheckOperation(Func<bool>? passes, Func<Task<bool>>? passesAsync, Func<string> failBody, bool isSkipped,
            object? actualObject, object? expectedObject, Func<(string, object?, string?)[]>? hintsFactory,
            Func<IReadOnlyList<AssertionException>?>? innerExceptionsFactory)
        {
            PassesSync = passes; PassesAsync = passesAsync; FailBody = failBody;
            IsSkipped = isSkipped; ActualObject = actualObject; ExpectedObject = expectedObject;
            HintsFactory = hintsFactory; InnerExceptionsFactory = innerExceptionsFactory;
        }

        public static CheckOperation Sync(Func<bool> passes, Func<string> failBody,
            bool isSkipped = false, object? actualObject = null,
            Func<(string, object?, string?)[]>? hintsFactory = null,
            Func<IReadOnlyList<AssertionException>?>? innerExceptionsFactory = null,
            object? expected = null, bool guard = false)
            => new(passes, null, failBody, isSkipped, actualObject, expected, hintsFactory, innerExceptionsFactory) { IsGuard = guard };

        public static CheckOperation Async(Func<Task<bool>> passesAsync, Func<string> failBody,
            bool isSkipped = false, object? actualObject = null,
            Func<(string, object?, string?)[]>? hintsFactory = null,
            Func<IReadOnlyList<AssertionException>?>? innerExceptionsFactory = null,
            object? expected = null, bool guard = false)
            => new(null, passesAsync, failBody, isSkipped, actualObject, expected, hintsFactory, innerExceptionsFactory) { IsGuard = guard };

        internal CheckOperation WithActual(object? actual)
            => new(PassesSync, PassesAsync, FailBody, IsSkipped, actual, ExpectedObject, HintsFactory, InnerExceptionsFactory) { IsGuard = IsGuard };

        /// <summary>
        /// Set for an operation whose real check is created only when it runs (a check on a projected value, which
        /// must not be computed while the chain is built). The pipeline creates it inside the same error handling as
        /// the check itself.
        /// </summary>
        internal Func<CheckOperation>? CreateAtRun { get; private init; }

        internal static CheckOperation Deferred(Func<CheckOperation> create)
            => new(null, null, () => string.Empty, false, null, null, null, null) { CreateAtRun = create };

        /// <summary>Like <see cref="CreateAtRun"/>, for a check that first awaits the value it reads (an asynchronously provided one).</summary>
        internal Func<Task<CheckOperation>>? CreateAtRunAsync { get; private init; }

        internal static CheckOperation Deferred(Func<Task<CheckOperation>> create)
            => new(null, null, () => string.Empty, false, null, null, null, null) { CreateAtRunAsync = create };
    }
}
