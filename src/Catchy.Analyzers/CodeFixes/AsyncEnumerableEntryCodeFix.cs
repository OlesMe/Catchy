using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Catchy.Analyzers.CodeFixes
{
    /// <summary>
    /// CATCHY003: replaces the sequence passed to <c>That(...)</c> with its items, <c>That(await sequence.ToListAsync())</c>.
    /// Offered only where that compiles: inside an async function, with a <c>ToListAsync</c> the sequence binds to.
    /// </summary>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AsyncEnumerableEntryCodeFix)), Shared]
    public sealed class AsyncEnumerableEntryCodeFix : CodeFixProvider
    {
        private const string Title = "Read the items: That(await sequence.ToListAsync())";

        public override ImmutableArray<string> FixableDiagnosticIds => [Diagnostics.AsyncEnumerableEntryAnalyzer.DiagnosticId];

        public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
            if (root?.FindNode(context.Diagnostics[0].Location.SourceSpan, getInnermostNodeForTie: true) is not ExpressionSyntax sequence)
                return;
            if (!CanAwait(sequence))
                return;

            var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
            var read = ToList(sequence);
            if (model?.GetSpeculativeSymbolInfo(sequence.SpanStart, read, SpeculativeBindingOption.BindAsExpression).Symbol is not IMethodSymbol)
                return;

            var replacement = SyntaxFactory.AwaitExpression(read).WithTriviaFrom(sequence);
            context.RegisterCodeFix(
                CodeAction.Create(Title, _ => Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(sequence, replacement))),
                    equivalenceKey: Title),
                context.Diagnostics);
        }

        private static InvocationExpressionSyntax ToList(ExpressionSyntax sequence)
        {
            var target = sequence.WithoutTrivia();
            if (target is not (IdentifierNameSyntax or MemberAccessExpressionSyntax or InvocationExpressionSyntax
                or ElementAccessExpressionSyntax or ParenthesizedExpressionSyntax or ObjectCreationExpressionSyntax))
            {
                target = SyntaxFactory.ParenthesizedExpression(target);
            }

            return SyntaxFactory.InvocationExpression(
                SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, target,
                    SyntaxFactory.IdentifierName("ToListAsync")));
        }

        // await is allowed in the nearest enclosing function only when it is async, and in top-level statements.
        private static bool CanAwait(SyntaxNode node)
        {
            foreach (var ancestor in node.Ancestors())
            {
                switch (ancestor)
                {
                    case AnonymousFunctionExpressionSyntax lambda:
                        return lambda.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword);
                    case LocalFunctionStatementSyntax local:
                        return local.Modifiers.Any(SyntaxKind.AsyncKeyword);
                    case BaseMethodDeclarationSyntax method:
                        return method.Modifiers.Any(SyntaxKind.AsyncKeyword);
                    case AccessorDeclarationSyntax:
                    case BasePropertyDeclarationSyntax:
                    case BaseFieldDeclarationSyntax:
                        return false;
                    case GlobalStatementSyntax:
                        return true;
                }
            }

            return false;
        }
    }
}
