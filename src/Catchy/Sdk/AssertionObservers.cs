namespace Catchy.Sdk
{
    /// <summary>
    /// Observers of the assertions of every asserter in the process, whatever its settings: for reporters and tracers, which
    /// don't create the asserters they report on. They see what <see cref="AssertionSettings.OnAssertion"/> sees and are called
    /// before it. A hook of one asserter belongs in its settings.
    /// </summary>
    public static class AssertionObservers
    {
        private static readonly object Gate = new();
        private static Func<AssertionInfo, ValueTask>[] _current = [];

        /// <summary>The observers as they are now; the array never changes.</summary>
        internal static Func<AssertionInfo, ValueTask>[] Current => Volatile.Read(ref _current);

        /// <summary>
        /// Adds an observer until the result is disposed. It may be called from several threads at once. An exception it throws
        /// is handled like that of an <see cref="AssertionSettings.OnAssertion"/> hook.
        /// </summary>
        public static IDisposable Add(Func<AssertionInfo, ValueTask> observer)
        {
            if (observer is null) throw new ArgumentNullException(nameof(observer));

            var subscription = new Subscription(observer);
            lock (Gate) Volatile.Write(ref _current, [.. _current, subscription.Observe]);
            return subscription;
        }

        // The delegate made here is unique, so the same observer added twice is removed once per subscription.
        private sealed class Subscription : IDisposable
        {
            private readonly Func<AssertionInfo, ValueTask> _observer;

            public Subscription(Func<AssertionInfo, ValueTask> observer)
            {
                _observer = observer;
                Observe = info => _observer(info);
            }

            public Func<AssertionInfo, ValueTask> Observe { get; }

            public void Dispose()
            {
                lock (Gate) Volatile.Write(ref _current, Array.FindAll(_current, o => !ReferenceEquals(o, Observe)));
            }
        }
    }
}
