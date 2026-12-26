using System.Globalization;

namespace Catchy.Sdk
{
    /// <summary>
    /// Failure messages are built in the invariant culture, so that a message reads the same on every machine: numbers,
    /// dates and times that a check interpolates into its text (<c>$"{expected}±{tolerance}"</c>) do not follow the
    /// machine's culture.
    /// </summary>
    internal static class MessageCulture
    {
        public static T Invariant<T>(Func<T> build)
        {
            var current = CultureInfo.CurrentCulture;
            if (ReferenceEquals(current, CultureInfo.InvariantCulture)) return build();
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try { return build(); }
            finally { CultureInfo.CurrentCulture = current; }
        }
    }
}
