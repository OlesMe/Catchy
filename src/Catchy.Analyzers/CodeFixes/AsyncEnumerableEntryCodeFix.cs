using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Catchy.Analyzers.CodeFixes
{
    /// <summary>CATCHY003: wraps the sequence passed to <c>That(...)</c> in a function, <c>That(() => sequence)</c>.</summary>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AsyncEnumerableEntryCodeFix)), Shared]
    public sealed class AsyncEnumerableEntryCodeFix : CodeFixProvider
    {
        private const string Title = "Pass a function: That(() => sequence)";

        public override ImmutableArray<string> FixableDiagnosticIds => [Diagnostics.AsyncEnumerableEntryAnalyzer.DiagnosticId];

        public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
            if (root?.FindNode(context.Diagnostics[0].Location.SourceSpan, getInnermostNodeForTie: true) is not ExpressionSyntax sequence)
                return;

            context.RegisterCodeFix(
                CodeAction.Create(Title, _ => WrapAsync(context.Document, root, sequence), equivalenceKey: Title),
                context.Diagnostics);
        }

        private static Task<Document> WrapAsync(Document document, SyntaxNode root, ExpressionSyntax sequence)
        {
            var lambda = SyntaxFactory.ParenthesizedLambdaExpression(sequence.WithoutTrivia())
                .WithTriviaFrom(sequence);
            return Task.FromResult(document.WithSyntaxRoot(root.ReplaceNode(sequence, lambda)));
        }
    }
}
