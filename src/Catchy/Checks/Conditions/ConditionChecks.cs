using System.Linq.Expressions;

namespace Catchy.Sdk
{
    public static class ConditionChecks
    {
        /// <summary>
        /// Passes when <paramref name="condition"/> is true. Each run evaluates it again, once per node; the failure shows
        /// the value of every part the last run reached, or the part that threw.
        /// </summary>
        public static CheckOperation Holds(Expression<Func<bool>> condition, string? conditionExpr, bool isSkipped)
        {
            ConditionEvaluator? last = null;
            Exception? thrown = null;
            return CheckOperation.Sync(
                () =>
                {
                    last = new ConditionEvaluator();
                    thrown = null;
                    try
                    {
                        return (bool)last.Evaluate(condition.Body)!;
                    }
                    // What the condition throws is its outcome: the failure names the part that threw.
                    catch (Exception ex)
                    {
                        thrown = ex;
                        return false;
                    }
                },
                () => ConditionText.Message(Headline(condition, conditionExpr), condition.Body, last!, thrown),
                isSkipped);
        }

        // The condition as written, without the "() =>" of its lambda.
        private static string Headline(Expression<Func<bool>> condition, string? conditionExpr)
        {
            var text = conditionExpr?.Trim();
            if (text is null || !text.StartsWith("()", StringComparison.Ordinal)) return ConditionText.Of(condition.Body);
            var arrow = text.IndexOf("=>", StringComparison.Ordinal);
            return arrow < 0 ? text : text.Substring(arrow + 2).Trim();
        }
    }
}
