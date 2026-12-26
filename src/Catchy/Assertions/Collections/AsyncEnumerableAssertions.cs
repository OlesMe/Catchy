using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Catchy.Sdk;

namespace Catchy
{
    public static partial class AsserterExtensions
    {
        /// <summary>
        /// Starts collection assertions over the items of an <see cref="IAsyncEnumerable{T}"/>:
        /// <c>Assert.That(() => repository.StreamAsync())</c>. The sequence is created and read to its end once, when the
        /// chain runs; every collection assertion then applies to the items read. A sequence that never ends must be
        /// bounded first (<c>Take(n)</c>).
        /// </summary>
        /// <remarks>
        /// The entry takes a function rather than the sequence itself: an overload of <c>That</c> for
        /// <see cref="IAsyncEnumerable{T}"/> would make <c>That(x)</c> ambiguous for every type that is also an
        /// <see cref="IEnumerable{T}"/> (an EF Core <c>DbSet&lt;T&gt;</c>, for one), on any C# version. A sequence passed
        /// without the function is reported by CATCHY003, with a fix that adds it.
        /// </remarks>
        public static ValueAssertions<IEnumerable<T>?> That<T>(this Asserter a, Func<IAsyncEnumerable<T>?> source, __._ _ = default,
            [CallerArgumentExpression(nameof(a))] string? aExpr = null,
            [CallerArgumentExpression(nameof(source))] string? vExpr = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0,
            [CallerMemberName] string? member = null)
        {
            var p = a.NewPipeline(
                        asserterExpr: aExpr,
                        methodName: "That",
                        valueExpr: vExpr,
                        file: file, line: line, member: member);
            return new ValueAssertions<IEnumerable<T>?>(p, () => ReadAllAsync(source()));
        }

        private static async Task<IEnumerable<T>?> ReadAllAsync<T>(IAsyncEnumerable<T>? sequence)
        {
            if (sequence is null) return null;
            var items = new List<T>();
            await foreach (var item in sequence.ConfigureAwait(false))
                items.Add(item);
            return items;
        }
    }
}
