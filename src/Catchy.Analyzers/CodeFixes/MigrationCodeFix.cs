using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Catchy.Analyzers.Migration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Catchy.Analyzers.CodeFixes
{
    /// <summary>
    /// CATCHY004: rewrites the statement in Catchy, awaits it, makes a void test method <c>async Task</c> and adds the usings
    /// it needs. A rewritten statement that does not compile is put back as it was.
    /// </summary>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MigrationCodeFix)), Shared]
    public sealed class MigrationCodeFix : CodeFixProvider
    {
        private const string Title = "Rewrite in Catchy";

        public override ImmutableArray<string> FixableDiagnosticIds => [Diagnostics.MigrationAnalyzer.DiagnosticId];

        // Document by document, so that the statements of one method share its change to async Task.
        public override FixAllProvider GetFixAllProvider()
            => FixAllProvider.Create((context, document, diagnostics)
                => RewriteAsync(document, [.. diagnostics.Select(d => d.Location.SourceSpan)], context.CancellationToken));

        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var rewritten = await RewriteAsync(context.Document, [context.Span], context.CancellationToken).ConfigureAwait(false);
            if (rewritten is null) return;

            context.RegisterCodeFix(
                CodeAction.Create(Title, _ => Task.FromResult(rewritten), equivalenceKey: Title),
                context.Diagnostics);
        }

        /// <summary>The document with the statements at <paramref name="spans"/> rewritten; null when none could be.</summary>
        private static async Task<Document?> RewriteAsync(Document document, IReadOnlyList<TextSpan> spans, CancellationToken ct)
        {
            var root = await document.GetSyntaxRootAsync(ct).ConfigureAwait(false) as CompilationUnitSyntax;
            var model = await document.GetSemanticModelAsync(ct).ConfigureAwait(false);
            if (root is null || model is null) return null;

            var statements = new Dictionary<SyntaxNode, StatementSyntax>();
            var originals = new Dictionary<SyntaxAnnotation, SyntaxNode>();
            var methods = new HashSet<MethodDeclarationSyntax>();
            bool addUsingStatic = false, addCatchy = false, addTasks = false;
            foreach (var span in spans)
            {
                if (root.FindNode(span, getInnermostNodeForTie: true).FirstAncestorOrSelf<ExpressionStatementSyntax>() is not { } statement
                    || statements.ContainsKey(statement))
                    continue;
                var context = MigrationPlan.ContextOf(statement);
                if (context == AwaitContext.None || MigrationPlan.TryCreate(statement, model, ct) is not { } plan) continue;

                var entry = Entry.At(model, statement.SpanStart, plan.UsesTask || context == AwaitContext.MakeAsync);
                addUsingStatic |= entry.AddUsingStatic;
                addCatchy |= entry.AddCatchy;
                addTasks |= entry.AddTasks;
                var annotation = new SyntaxAnnotation();
                originals[annotation] = statement;
                statements[statement] = SyntaxFactory.ParseStatement(plan.Render(entry.Text))
                    .WithTriviaFrom(statement)
                    .WithAdditionalAnnotations(annotation);
                if (context == AwaitContext.MakeAsync)
                    methods.Add(statement.FirstAncestorOrSelf<MethodDeclarationSyntax>()!);
            }
            if (statements.Count == 0) return null;

            var methodAnnotations = methods.ToDictionary(m => m, m =>
            {
                var annotation = new SyntaxAnnotation();
                originals[annotation] = m;
                return annotation;
            });
            var newRoot = root.ReplaceNodes(statements.Keys.Concat(methods), (original, current) => original is MethodDeclarationSyntax method
                ? MakeAsync((MethodDeclarationSyntax)current).WithAdditionalAnnotations(methodAnnotations[method])
                : statements[original]);
            newRoot = AddUsings(newRoot, addUsingStatic, addCatchy, addTasks);

            return await PutBackWhatDoesNotCompileAsync(document.WithSyntaxRoot(newRoot), originals, ct).ConfigureAwait(false);
        }

        // A statement with an error in it goes back to its source; a method left without an await goes back to void.
        private static async Task<Document?> PutBackWhatDoesNotCompileAsync(Document document,
            Dictionary<SyntaxAnnotation, SyntaxNode> originals, CancellationToken ct)
        {
            var root = await document.GetSyntaxRootAsync(ct).ConfigureAwait(false);
            var model = await document.GetSemanticModelAsync(ct).ConfigureAwait(false);
            if (root is null || model is null) return null;

            var rewritten = originals.Where(o => o.Value is StatementSyntax)
                .Select(o => (Node: root.GetAnnotatedNodes(o.Key).Single(), Original: o.Value))
                .ToList();
            var failed = rewritten
                .Where(r => model.GetDiagnostics(r.Node.Span, ct).Any(d => d.Severity == DiagnosticSeverity.Error))
                .ToDictionary(r => r.Node, r => r.Original);
            if (failed.Count == rewritten.Count) return null;
            if (failed.Count == 0) return document;

            root = root.ReplaceNodes(failed.Keys, (node, _) => failed[node]);
            var unchanged = originals.Where(o => o.Value is MethodDeclarationSyntax)
                .Select(o => (Node: (MethodDeclarationSyntax)root.GetAnnotatedNodes(o.Key).Single(), Original: (MethodDeclarationSyntax)o.Value))
                .Where(m => !Awaits(m.Node))
                .ToDictionary(m => m.Node, m => m.Original);
            root = root.ReplaceNodes(unchanged.Keys,
                (node, current) => current.WithModifiers(unchanged[node].Modifiers).WithReturnType(unchanged[node].ReturnType));
            return document.WithSyntaxRoot(root);
        }

        private static bool Awaits(MethodDeclarationSyntax method)
            => method.Body!.DescendantNodes(n => n is not AnonymousFunctionExpressionSyntax and not LocalFunctionStatementSyntax)
                .OfType<AwaitExpressionSyntax>().Any();

        private static MethodDeclarationSyntax MakeAsync(MethodDeclarationSyntax method)
        {
            var task = SyntaxFactory.IdentifierName("Task").WithTriviaFrom(method.ReturnType);
            if (method.Modifiers.Count == 0)
            {
                var asyncKeyword = SyntaxFactory.Token(method.ReturnType.GetLeadingTrivia(), SyntaxKind.AsyncKeyword,
                    SyntaxFactory.TriviaList(SyntaxFactory.Space));
                return method.WithModifiers(SyntaxFactory.TokenList(asyncKeyword)).WithReturnType(task.WithLeadingTrivia());
            }
            return method.AddModifiers(SyntaxFactory.Token(SyntaxKind.AsyncKeyword).WithTrailingTrivia(SyntaxFactory.Space))
                .WithReturnType(task);
        }

        private static CompilationUnitSyntax AddUsings(CompilationUnitSyntax root, bool usingStatic, bool catchy, bool tasks)
        {
            var newLine = root.ToFullString().Contains("\r\n") ? "\r\n" : "\n";
            var lines = new List<string>();
            if (tasks) lines.Add("using System.Threading.Tasks;");
            if (catchy) lines.Add("using Catchy;");
            if (usingStatic) lines.Add("using static Catchy.StatelessAlias;");
            if (lines.Count == 0) return root;

            var usings = SyntaxFactory.ParseCompilationUnit(string.Concat(lines.Select(l => l + newLine))).Usings;
            return root.AddUsings([.. usings]);
        }
    }
}
