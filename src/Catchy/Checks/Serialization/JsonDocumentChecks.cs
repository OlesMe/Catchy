using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Catchy.Sdk
{
    public static class JsonDocumentChecks
    {
        public static CheckOperation IsNull(JsonDocument? actual, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is null,
                () => "Expected JsonDocument to be null",
                isSkipped);

        public static CheckOperation IsNotNull(JsonDocument? actual, bool isSkipped)
            => CheckOperation.Sync(
                () => actual is not null,
                () => "Expected JsonDocument to be non-null",
                isSkipped, guard: true);

        public static CheckOperation Is(JsonDocument? actual, string? expectedJson, Func<StringComparison> getComparison, bool isSkipped, string? expectedExpr = null)
            => CheckOperation.Sync(
                () =>
                {
                    if (actual is null && expectedJson is null) return true;
                    if (actual is null || expectedJson is null) return false;
                    try
                    {
                        using var expDoc = JsonDocument.Parse(expectedJson);
                        return JsonChecks.JsonElementsEqual(actual.RootElement, expDoc.RootElement);
                    }
                    catch
                    {
                        // fallback to string equality
                        return string.Equals(actual.RootElement.GetRawText(), expectedJson, getComparison());
                    }
                },
                () => actual is null
                    ? $"Expected JSON document to equal {ExprFormat.Inline(expectedJson, expectedExpr)}, but was null"
                    : $"Expected JSON document to equal {ExprFormat.Inline(expectedJson, expectedExpr)}",
                isSkipped);

        public static CheckOperation IsNot(JsonDocument? actual, string? unexpectedJson, Func<StringComparison> getComparison, bool isSkipped, string? unexpectedExpr = null)
            => CheckOperation.Sync(
                () =>
                {
                    if (actual is null && unexpectedJson is null) return false;
                    if (actual is null || unexpectedJson is null) return true;
                    try
                    {
                        using var expDoc = JsonDocument.Parse(unexpectedJson);
                        return !JsonChecks.JsonElementsEqual(actual.RootElement, expDoc.RootElement);
                    }
                    catch
                    {
                        return !string.Equals(actual.RootElement.GetRawText(), unexpectedJson, getComparison());
                    }
                },
                () => $"Expected JSON document not to equal {ExprFormat.Inline(unexpectedJson, unexpectedExpr)}",
                isSkipped);

        [RequiresUnreferencedCode(Trimming.JsonSerialization), RequiresDynamicCode(Trimming.JsonSerialization)]
        public static CheckOperation IsEquivalentTo(JsonDocument? actual, object? expected, string? expectedExpr, bool isSkipped)
            => CheckOperation.Sync(
                () => Equivalent(actual, expected),
                () =>
                {
                    if (actual is null) return "Expected a JSON document, but was null";
                    if (expected is null) return $"Expected equivalent to null, but was {ValueFormatter.Format(actual)}";
                    return $"Expected JSON document to be equivalent to {ExprFormat.Inline(expected, expectedExpr)}";
                },
                isSkipped);

        [RequiresUnreferencedCode(Trimming.JsonSerialization), RequiresDynamicCode(Trimming.JsonSerialization)]
        public static CheckOperation IsNotEquivalentTo(JsonDocument? actual, object? unexpected, string? unexpectedExpr, bool isSkipped)
            => CheckOperation.Sync(
                () => !Equivalent(actual, unexpected),
                () => $"Expected JSON document not to be equivalent to {ExprFormat.Inline(unexpected, unexpectedExpr)}",
                isSkipped);

        // JSON text compares by structure; any other value is serialized and its JSON compared.
        [RequiresUnreferencedCode(Trimming.JsonSerialization), RequiresDynamicCode(Trimming.JsonSerialization)]
        private static bool Equivalent(JsonDocument? actual, object? expected)
        {
            if (actual is null || expected is null) return actual is null && expected is null;
            if (expected is string s)
            {
                try
                {
                    using var expDoc = JsonDocument.Parse(s);
                    return JsonChecks.JsonElementsEqual(actual.RootElement, expDoc.RootElement);
                }
                catch (JsonException)
                {
                    return string.Equals(actual.RootElement.GetRawText(), s, StringComparison.Ordinal);
                }
            }

            using var doc = JsonDocument.Parse(JsonSerializer.Serialize(expected, expected.GetType()));
            return JsonChecks.JsonElementsEqual(actual.RootElement, doc.RootElement);
        }
    }
}
