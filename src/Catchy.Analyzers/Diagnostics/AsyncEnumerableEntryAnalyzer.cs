using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Catchy.Analyzers.Diagnostics
{
    /// <summary>
    /// CATCHY003: an <c>IAsyncEnumerable&lt;T&gt;</c> passed to <c>That(...)</c> as it is starts the object chain, which
    /// asserts on the sequence object rather than on its items. Collection assertions take the items read first:
    /// <c>That(await sequence.ToListAsync())</c>.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class AsyncEnumerableEntryAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticId = "CATCHY003";

        private static readonly DiagnosticDescriptor Rule = new(
            DiagnosticId,
            title: "An IAsyncEnumerable<T> passed to That(...) is asserted as an object",
            messageFormat: "'{0}' is an IAsyncEnumerable<T>: That(...) asserts on the sequence object, not on its items; read them first, That(await {0}.ToListAsync())",
            category: "Usage",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "Catchy has no entry for IAsyncEnumerable<T>: passed as it is, the sequence starts the object chain over the sequence object. Collection assertions take its items, read first with ToListAsync (System.Linq.AsyncEnumerable in .NET 10, the System.Linq.Async package before it).");

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                var asyncEnumerable = start.Compilation.GetTypeByMetadataName("System.Collections.Generic.IAsyncEnumerable`1");
                var asserter = start.Compilation.GetTypeByMetadataName("Catchy.Asserter");
                if (asyncEnumerable is null || asserter is null) return;
                start.RegisterSyntaxNodeAction(c => Analyze(c, asyncEnumerable, asserter), SyntaxKind.InvocationExpression);
            });
        }

        private static void Analyze(SyntaxNodeAnalysisContext ctx, INamedTypeSymbol asyncEnumerable, INamedTypeSymbol asserter)
        {
            var invocation = (InvocationExpressionSyntax)ctx.Node;
            if (invocation.ArgumentList.Arguments.Count == 0) return;
            if (ctx.SemanticModel.GetSymbolInfo(invocation, ctx.CancellationToken).Symbol is not IMethodSymbol method) return;
            if (method.Name != "That" || !DerivesFrom(method.ReceiverType, asserter)) return;

            // The object entries: the value parameter is object, so the sequence did not reach a typed entry.
            if (method.Parameters.Length == 0 || method.Parameters[0].Type.SpecialType != SpecialType.System_Object) return;

            var argument = invocation.ArgumentList.Arguments[0].Expression;
            var type = ctx.SemanticModel.GetTypeInfo(argument, ctx.CancellationToken).Type;
            if (!IsAsyncEnumerable(type, asyncEnumerable)) return;

            ctx.ReportDiagnostic(Diagnostic.Create(Rule, argument.GetLocation(), argument.ToString()));
        }

        private static bool IsAsyncEnumerable(ITypeSymbol? type, INamedTypeSymbol asyncEnumerable)
            => type is not null
            && (SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, asyncEnumerable)
                || type.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i.OriginalDefinition, asyncEnumerable)));

        private static bool DerivesFrom(ITypeSymbol? type, INamedTypeSymbol baseType)
        {
            for (var t = type; t is not null; t = t.BaseType)
                if (SymbolEqualityComparer.Default.Equals(t, baseType)) return true;
            return false;
        }
    }
}
