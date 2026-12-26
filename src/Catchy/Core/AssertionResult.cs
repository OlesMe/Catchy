using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Catchy
{
    public sealed class AssertionResult<T>
    {
        private T? _value;
        private bool _hasValue;

        internal void Set(T value) { _value = value; _hasValue = true; }

        /// <summary>True once the check that captures the value has run and passed.</summary>
        public bool HasValue => _hasValue;

        /// <summary>
        /// The captured value. Throws when there is none: the chain has not been awaited yet, or the check that captures
        /// it failed (in soft mode) or was skipped.
        /// </summary>
        public T Value => _hasValue
            ? _value!
            : throw new InvalidOperationException(
                "AssertionResult has no value: await the assertion chain first; in soft mode or with When(...), the check "
                + "that captures it may have failed or been skipped (see HasValue).");

        [EditorBrowsable(EditorBrowsableState.Never)]
        public TaskAwaiter<T> GetAwaiter() => Task.FromResult(Value).GetAwaiter();
    }
}
