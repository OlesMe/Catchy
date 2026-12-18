namespace Catchy.Sdk
{
    internal static class ThrowMessages
    {
        // An exception of the expected type whose condition did not hold is told apart from one of another type:
        // naming the same type twice would hide what failed.
        internal static string Threw(string subject, Type expected, Exception thrown)
            => expected.IsInstanceOfType(thrown)
                ? $"Expected {subject} to throw {expected.Name} matching the condition, but threw {thrown.GetType().Name}: \"{thrown.Message}\""
                : $"Expected {subject} to throw {expected.Name}, but threw {thrown.GetType().Name}";
    }
}
