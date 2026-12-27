using System.Collections.Immutable;
using System.Linq;
using Catchy.Analyzers.Migration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Catchy.Analyzers.Diagnostics
{
    /// <summary>
    /// CATCHY004: a FluentAssertions, AwesomeAssertions or Shouldly assertion statement whose every call has a one-to-one
    /// Catchy counterpart, where the statement can be awaited. The code fix rewrites it.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class MigrationAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticId = "CATCHY004";

        private static readonly DiagnosticDescriptor Rule = new(
            DiagnosticId,
            title: "An assertion of another library has a Catchy counterpart",
            messageFormat: "This {0} assertion has a Catchy counterpart: {1}",
            category: "Migration",
            DiagnosticSeverity.Info,
            isEnabledByDefault: true,
            description: "Reported for FluentAssertions, AwesomeAssertions and Shouldly statements that map call for call to Catchy. The fix rewrites the statement, awaits it and makes a void test method async Task.");

        private static readonly string[] Libraries = ["FluentAssertions", "AwesomeAssertions", "Shouldly"];

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                var namespaces = start.Compilation.GlobalNamespace.GetNamespaceMembers().Select(n => n.Name).ToImmutableHashSet();
                if (start.Compilation.GetTypeByMetadataName("Catchy.Asserter") is null || !Libraries.Any(namespaces.Contains))
                    return;
                start.RegisterSyntaxNodeAction(Analyze, SyntaxKind.ExpressionStatement);
            });
        }

        private static void Analyze(SyntaxNodeAnalysisContext ctx)
        {
            var statement = (ExpressionStatementSyntax)ctx.Node;
            if (MigrationPlan.ContextOf(statement) == AwaitContext.None) return;
            if (MigrationPlan.TryCreate(statement, ctx.SemanticModel, ctx.CancellationToken) is not { } plan) return;

            var entry = Entry.At(ctx.SemanticModel, statement.SpanStart, plan.UsesTask);
            ctx.ReportDiagnostic(Diagnostic.Create(Rule, statement.GetLocation(), plan.Library, plan.Render(entry.Text)));
        }
    }
}
