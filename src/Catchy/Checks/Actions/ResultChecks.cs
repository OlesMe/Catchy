using System.Linq.Expressions;

namespace Catchy.Sdk
{
    /// <summary>
    /// The checks of <c>Returns</c>: each run calls the function again and checks its result, so a polled, retried or
    /// held function chain checks a new result on every attempt.
    /// </summary>
    public static class ResultChecks
    {
        /// <summary>The result makes <paramref name="condition"/> true; the failure shows each part of it, the result included.</summary>
        public static CheckOperation Returns<T>(Func<Task<T>> func, Expression<Func<T, bool>> condition, string? conditionExpr, bool isSkipped)
        {
            Exception? funcThrew = null;
            Exception? conditionThrew = null;
            ConditionEvaluator? last = null;
            return CheckOperation.Async(
                async () =>
                {
                    funcThrew = conditionThrew = null;
                    last = null;
                    T result;
                    try
                    {
                        result = await func().ConfigureAwait(false);
                    }
                    // What the function throws is the attempt's outcome, as for Succeeds.
                    catch (Exception ex)
                    {
                        funcThrew = ex;
                        return false;
                    }
                    last = new ConditionEvaluator(new Dictionary<ParameterExpression, object?> { [condition.Parameters[0]] = result });
                    try
                    {
                        return (bool)last.Evaluate(condition.Body)!;
                    }
                    // What the condition throws is its outcome: the failure names the part that threw.
                    catch (Exception ex)
                    {
                        conditionThrew = ex;
                        return false;
                    }
                },
                () => funcThrew is not null
                    ? Threw(funcThrew)
                    : ConditionText.Message(Body(conditionExpr) ?? ConditionText.Of(condition.Body), condition.Body, last!, conditionThrew),
                isSkipped);
        }

        /// <summary>
        /// The chain <paramref name="check"/> builds on the result passes. It runs as part of this check, so only this
        /// chain's outcome reaches hooks and soft collection, whatever asserter started the inner one.
        /// </summary>
        public static CheckOperation Returns<T>(Func<Task<T>> func, Func<T, ValueAssertions> check, string? checkExpr, bool isSkipped)
        {
            Exception? funcThrew = null;
            AssertionException? failed = null;
            object? result = null;
            return CheckOperation.Async(
                async () =>
                {
                    funcThrew = failed = null;
                    T value;
                    try
                    {
                        value = await func().ConfigureAwait(false);
                    }
                    // What the function throws is the attempt's outcome, as for Succeeds.
                    catch (Exception ex)
                    {
                        funcThrew = ex;
                        return false;
                    }
                    result = value;
                    // What the check itself throws, other than a failed chain, is a fault of the check and fails as one.
                    var chain = check(value) ?? throw new InvalidOperationException("The check passed to Returns returned no chain.");
                    try
                    {
                        await chain.GetPipeline().RunAsProbeAsync().ConfigureAwait(false);
                        return true;
                    }
                    catch (AssertionException ex)
                    {
                        failed = ex;
                        return false;
                    }
                },
                () => funcThrew is not null
                    ? Threw(funcThrew)
                    : $"Expected the result to pass {Body(checkExpr) ?? "the check"}, but:"
                        + "\n  " + (failed!.Body ?? failed.Message).Replace("\n", "\n  ")
                        + $"\n  {Parameter(checkExpr) ?? "result"} = {ValueFormatter.Format(result)}",
                isSkipped);
        }

        private static string Threw(Exception ex)
            => $"Expected func to return a result, but it threw {TypeHelper.FriendlyName(ex.GetType())}: {ex.Message}";

        // A lambda as written, without its parameter list and arrow: "o => o.Total > 0" gives "o.Total > 0".
        private static string? Body(string? lambdaExpr)
        {
            var text = lambdaExpr?.Trim();
            if (text is null) return null;
            var arrow = text.IndexOf("=>", StringComparison.Ordinal);
            return arrow < 0 ? text : text.Substring(arrow + 2).Trim();
        }

        private static string? Parameter(string? lambdaExpr)
        {
            var text = lambdaExpr?.Trim();
            var arrow = text?.IndexOf("=>", StringComparison.Ordinal) ?? -1;
            if (arrow < 0) return null;
            var name = text!.Substring(0, arrow).Trim().TrimStart('(').TrimEnd(')').Trim();
            return name.Length == 0 || name.Contains(',') ? null : name;
        }
    }
}
