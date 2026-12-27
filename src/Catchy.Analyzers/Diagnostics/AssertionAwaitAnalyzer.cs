using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Catchy.Analyzers.Diagnostics
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class AssertionAwaitAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticId = "CATCHY001";
        public const string DetachedAmbientSoftDiagnosticId = "CATCHY002";
        private static readonly LocalizableString Title = "Assertion chain must be awaited or its result consumed";
        private static readonly LocalizableString MessageFormat = "Assertion chain should be awaited or its result used";
        private static readonly LocalizableString Description = "Fluent assertion chains return an object that starts an async pipeline; forgetting to await the chain will not execute the assertions.";
        private static readonly LocalizableString DetachedAmbientSoftTitle = "AmbientSoft soft assertions should not run in detached async contexts";
        private static readonly LocalizableString DetachedAmbientSoftMessage = "AmbientSoft soft assertions can lose context in detached async execution; use an explicit soft asserter instance instead";
        private static readonly LocalizableString DetachedAmbientSoftDescription = "AmbientSoft soft assertions depend on test-scoped ambient context. Detached execution like Task.Run or Parallel.ForEach can break accumulation and flush ownership; use an explicit soft asserter instance for detached work.";
        private const string Category = "Usage";

        private static readonly DiagnosticDescriptor Rule = new(
            DiagnosticId,
            Title,
            MessageFormat,
            Category,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: Description);

        private static readonly DiagnosticDescriptor DetachedAmbientSoftRule = new(
            DetachedAmbientSoftDiagnosticId,
            DetachedAmbientSoftTitle,
            DetachedAmbientSoftMessage,
            Category,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: DetachedAmbientSoftDescription);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule, DetachedAmbientSoftRule];

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
        }

        private static void AnalyzeInvocation(SyntaxNodeAnalysisContext ctx)
        {
            var invocation = (InvocationExpressionSyntax)ctx.Node;

            // Only the last call of a chain: in Assert.That(x).Is(1).Because("..."), That and Is are receivers of the next call.
            if (invocation.Parent is MemberAccessExpressionSyntax) return;

            // A Catchy chain is any value of a type derived from Catchy.ValueAssertions, whichever method ended it
            // (a built-in check, Because/When, or a custom assertion), that starts in this expression from an asserter
            // (Assert.That(...)). Calls that configure a chain received from elsewhere, like a.Link(...) inside a custom
            // assertion, don't start one.
            if (!IsAssertionChain(ctx.SemanticModel.GetTypeInfo(invocation).Type)) return;
            if (!StartsFromAsserter(invocation, ctx.SemanticModel)) return;

            if (IsDetachedAmbientSoftAssertion(invocation, ctx.SemanticModel))
            {
                var detachedDiag = Diagnostic.Create(DetachedAmbientSoftRule, invocation.GetLocation());
                ctx.ReportDiagnostic(detachedDiag);
            }

            if (!IsUnconsumedAssertionPattern(invocation, ctx.SemanticModel))
                return;

            // report diagnostic at invocation location (message does not reference symbols/names)
            var diag = Diagnostic.Create(Rule, invocation.GetLocation());
            ctx.ReportDiagnostic(diag);
        }

        private static bool IsUnconsumedAssertionPattern(InvocationExpressionSyntax invocation, SemanticModel semanticModel)
        {
            ExpressionSyntax current = invocation;
            while (current.Parent is ParenthesizedExpressionSyntax parenthesized)
                current = parenthesized;

            return current.Parent is ExpressionStatementSyntax
                || current.Parent is EqualsValueClauseSyntax
                || current.Parent is AssignmentExpressionSyntax { Parent: ExpressionStatementSyntax }
                || IsDiscardedLambdaBody(current, semanticModel);
        }

        // x => Assert.That(x).Is(1) passed as an Action<T>: the lambda returns nothing, so the chain is dropped unawaited.
        internal static bool IsDiscardedLambdaBody(ExpressionSyntax body, SemanticModel semanticModel)
            => body.Parent is LambdaExpressionSyntax lambda
                && lambda.ExpressionBody == body
                && semanticModel.GetTypeInfo(lambda).ConvertedType is INamedTypeSymbol { DelegateInvokeMethod.ReturnsVoid: true };

        private static bool IsDetachedAmbientSoftAssertion(
            InvocationExpressionSyntax invocation,
            SemanticModel semanticModel)
        {
            return UsesAmbientSoftEntry(invocation, semanticModel)
                && IsInsideDetachedExecution(invocation, semanticModel);
        }

        private static bool UsesAmbientSoftEntry(
            InvocationExpressionSyntax invocation,
            SemanticModel semanticModel)
        {
            foreach (var nestedInvocation in invocation.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
            {
                var symbol = semanticModel.GetSymbolInfo(nestedInvocation).Symbol as IMethodSymbol;
                if (symbol?.Name is not ("That" or "Holds"))
                    continue;

                if (nestedInvocation.Expression is not MemberAccessExpressionSyntax memberAccess)
                    continue;

                if (semanticModel.GetSymbolInfo(memberAccess.Expression).Symbol is not IPropertySymbol receiverSymbol)
                    continue;

                var containingType = receiverSymbol.ContainingType?.ToDisplayString();
                if ((containingType == "Catchy.AmbientSoft" && receiverSymbol.Name == "Verify")
                    || (containingType == "Catchy.AmbientAlias" && receiverSymbol.Name == "Verify"))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsInsideDetachedExecution(
            InvocationExpressionSyntax invocation,
            SemanticModel semanticModel)
        {
            var anonymousFunction = invocation.Ancestors().OfType<AnonymousFunctionExpressionSyntax>().FirstOrDefault();
            if (anonymousFunction is null)
                return false;

            if (anonymousFunction.Parent is not ArgumentSyntax argument
                || argument.Parent?.Parent is not InvocationExpressionSyntax detachedInvocation)
            {
                return false;
            }

            var symbolInfo = semanticModel.GetSymbolInfo(detachedInvocation);
            var method = symbolInfo.Symbol as IMethodSymbol
                ?? symbolInfo.CandidateSymbols.OfType<IMethodSymbol>().FirstOrDefault();

            if (method is null)
                return false;

            var containingType = method.ContainingType?.ToDisplayString();
            return (containingType == "System.Threading.Tasks.Task" && method.Name == "Run")
                || (containingType == "System.Threading.Tasks.TaskFactory" && method.Name == "StartNew")
                || (containingType == "System.Threading.Tasks.Parallel"
                    && (method.Name == "ForEach" || method.Name == "ForEachAsync" || method.Name == "Invoke"));
        }

        private static bool IsAssertionChain(ITypeSymbol? type) => DerivesFrom(type, "Catchy.ValueAssertions");

        // Walks the chain's receivers (Is <- That <- Assert) looking for a call made on an asserter.
        private static bool StartsFromAsserter(InvocationExpressionSyntax invocation, SemanticModel semanticModel)
        {
            ExpressionSyntax? current = invocation;
            while (current is InvocationExpressionSyntax call)
            {
                if (semanticModel.GetSymbolInfo(call).Symbol is IMethodSymbol method
                    && DerivesFrom(method.ReceiverType, "Catchy.Asserter"))
                    return true;
                current = (call.Expression as MemberAccessExpressionSyntax)?.Expression;
            }
            return false;
        }

        private static bool DerivesFrom(ITypeSymbol? type, string baseName)
        {
            for (var t = type; t is not null; t = t.BaseType)
                if (t.ToDisplayString() == baseName) return true;
            return false;
        }
    }
}
