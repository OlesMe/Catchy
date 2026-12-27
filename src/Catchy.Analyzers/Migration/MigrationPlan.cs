using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Catchy.Analyzers.Migration
{
    /// <summary>What a subject must be for an assertion to have its Catchy counterpart.</summary>
    internal enum Receiver { Any, NotCollection, String, Collection, StringOrCollection, Bool, Comparable, Floating, Delegate }

    /// <summary>The Catchy counterpart of one assertion method.</summary>
    internal sealed class Mapping(string catchy, int values, Receiver receiver, bool ignoreCase = false, string? second = null,
        string? argument = null)
    {
        public string Catchy { get; } = catchy;

        /// <summary>The value arguments it takes (the reason message is not one).</summary>
        public int Values { get; } = values;

        public Receiver Receiver { get; } = receiver;

        /// <summary>The source assertion ignores case on strings by default (Shouldly).</summary>
        public bool IgnoreCase { get; } = ignoreCase;

        /// <summary>The parameter name of the second value, when it takes two (a tolerance).</summary>
        public string? Second { get; } = second;

        /// <summary>The argument the counterpart always takes: ContainSingle() is HasCountOf(1).</summary>
        public string? Argument { get; } = argument;
    }

    /// <summary>One assertion of the chain, as it is written in Catchy.</summary>
    internal sealed class Step(string name, string? typeArguments, IReadOnlyList<ExpressionSyntax> values, bool andBefore)
    {
        public string Name { get; } = name;
        public string? TypeArguments { get; } = typeArguments;
        public IReadOnlyList<ExpressionSyntax> Values { get; } = values;
        public bool AndBefore { get; } = andBefore;
    }

    /// <summary>
    /// A FluentAssertions, AwesomeAssertions or Shouldly assertion statement with a one-to-one Catchy counterpart, and the
    /// Catchy statement that replaces it. Null from <see cref="TryCreate"/> when any part of the statement has none.
    /// </summary>
    internal sealed class MigrationPlan(string library, string subject, List<Step> steps, ExpressionSyntax? because, bool ignoreCase)
    {
        public string Library { get; } = library;

        /// <summary>The text of the value passed to <c>That(...)</c>.</summary>
        public string Subject { get; } = subject;

        public List<Step> Steps { get; } = steps;
        public ExpressionSyntax? Because { get; } = because;
        public bool IgnoreCase { get; } = ignoreCase;

        /// <summary>Whether the subject needed <c>Task.CompletedTask</c> to become a <c>Func&lt;Task&gt;</c>.</summary>
        public bool UsesTask => Subject.Contains("Task.CompletedTask");

        // ---- the mapping tables ----

        private static readonly Dictionary<string, Mapping> Fluent = new(StringComparer.Ordinal)
        {
            ["Be"] = new("Is", 1, Receiver.NotCollection),
            ["NotBe"] = new("IsNot", 1, Receiver.NotCollection),
            ["BeNull"] = new("IsNull", 0, Receiver.Any),
            ["NotBeNull"] = new("IsNotNull", 0, Receiver.Any),
            ["BeTrue"] = new("IsTrue", 0, Receiver.Bool),
            ["BeFalse"] = new("IsFalse", 0, Receiver.Bool),
            ["BeEquivalentTo"] = new("IsEquivalentTo", 1, Receiver.Any),
            ["NotBeEquivalentTo"] = new("IsNotEquivalentTo", 1, Receiver.Any),
            ["BeSameAs"] = new("IsSameReferenceAs", 1, Receiver.Any),
            ["NotBeSameAs"] = new("IsNotSameReferenceAs", 1, Receiver.Any),
            ["BeEmpty"] = new("IsEmpty", 0, Receiver.StringOrCollection),
            ["NotBeEmpty"] = new("IsNotEmpty", 0, Receiver.StringOrCollection),
            ["BeNullOrEmpty"] = new("IsNullOrEmpty", 0, Receiver.String),
            ["NotBeNullOrEmpty"] = new("IsNotNullOrEmpty", 0, Receiver.String),
            ["BeNullOrWhiteSpace"] = new("IsNullOrWhiteSpace", 0, Receiver.String),
            ["NotBeNullOrWhiteSpace"] = new("IsNotNullOrWhiteSpace", 0, Receiver.String),
            ["Contain"] = new("Contains", 1, Receiver.StringOrCollection),
            ["NotContain"] = new("DoesNotContain", 1, Receiver.StringOrCollection),
            ["StartWith"] = new("StartsWith", 1, Receiver.String),
            ["EndWith"] = new("EndsWith", 1, Receiver.String),
            ["NotStartWith"] = new("DoesNotStartWith", 1, Receiver.String),
            ["NotEndWith"] = new("DoesNotEndWith", 1, Receiver.String),
            ["HaveLength"] = new("HasLength", 1, Receiver.String),
            ["MatchRegex"] = new("Matches", 1, Receiver.String),
            ["HaveCount"] = new("HasCountOf", 1, Receiver.Collection),
            ["ContainSingle"] = new("HasCountOf", 0, Receiver.Collection, argument: "1"),
            ["Equal"] = new("IsSequenceEqualTo", 1, Receiver.Collection),
            ["BeInAscendingOrder"] = new("IsInAscendingOrder", 0, Receiver.Collection),
            ["BeInDescendingOrder"] = new("IsInDescendingOrder", 0, Receiver.Collection),
            ["OnlyHaveUniqueItems"] = new("HasDistinctItems", 0, Receiver.Collection),
            ["BeGreaterThan"] = new("IsGreaterThan", 1, Receiver.Comparable),
            ["BeGreaterThanOrEqualTo"] = new("IsGreaterThanOrEqualTo", 1, Receiver.Comparable),
            ["BeGreaterOrEqualTo"] = new("IsGreaterThanOrEqualTo", 1, Receiver.Comparable),
            ["BeLessThan"] = new("IsLessThan", 1, Receiver.Comparable),
            ["BeLessThanOrEqualTo"] = new("IsLessThanOrEqualTo", 1, Receiver.Comparable),
            ["BeLessOrEqualTo"] = new("IsLessThanOrEqualTo", 1, Receiver.Comparable),
            ["BePositive"] = new("IsPositive", 0, Receiver.Comparable),
            ["BeNegative"] = new("IsNegative", 0, Receiver.Comparable),
            ["BeApproximately"] = new("IsCloseTo", 2, Receiver.Floating, second: "precision"),
            ["Throw"] = new("Throws", 0, Receiver.Delegate),
            ["ThrowAsync"] = new("Throws", 0, Receiver.Delegate),
            ["NotThrow"] = new("DoesNotThrow", 0, Receiver.Delegate),
            ["NotThrowAsync"] = new("DoesNotThrow", 0, Receiver.Delegate),
        };

        private static readonly Dictionary<string, Mapping> Shouldly = new(StringComparer.Ordinal)
        {
            ["ShouldBe"] = new("Is", 1, Receiver.NotCollection),
            ["ShouldNotBe"] = new("IsNot", 1, Receiver.NotCollection),
            ["ShouldBeNull"] = new("IsNull", 0, Receiver.Any),
            ["ShouldNotBeNull"] = new("IsNotNull", 0, Receiver.Any),
            ["ShouldBeTrue"] = new("IsTrue", 0, Receiver.Bool),
            ["ShouldBeFalse"] = new("IsFalse", 0, Receiver.Bool),
            ["ShouldBeEquivalentTo"] = new("IsEquivalentTo", 1, Receiver.Any),
            ["ShouldBeSameAs"] = new("IsSameReferenceAs", 1, Receiver.Any),
            ["ShouldNotBeSameAs"] = new("IsNotSameReferenceAs", 1, Receiver.Any),
            ["ShouldBeEmpty"] = new("IsEmpty", 0, Receiver.StringOrCollection),
            ["ShouldNotBeEmpty"] = new("IsNotEmpty", 0, Receiver.StringOrCollection),
            ["ShouldBeNullOrEmpty"] = new("IsNullOrEmpty", 0, Receiver.String),
            ["ShouldNotBeNullOrEmpty"] = new("IsNotNullOrEmpty", 0, Receiver.String),
            ["ShouldBeNullOrWhiteSpace"] = new("IsNullOrWhiteSpace", 0, Receiver.String),
            ["ShouldNotBeNullOrWhiteSpace"] = new("IsNotNullOrWhiteSpace", 0, Receiver.String),
            ["ShouldContain"] = new("Contains", 1, Receiver.StringOrCollection, ignoreCase: true),
            ["ShouldNotContain"] = new("DoesNotContain", 1, Receiver.StringOrCollection, ignoreCase: true),
            ["ShouldStartWith"] = new("StartsWith", 1, Receiver.String, ignoreCase: true),
            ["ShouldEndWith"] = new("EndsWith", 1, Receiver.String, ignoreCase: true),
            ["ShouldNotStartWith"] = new("DoesNotStartWith", 1, Receiver.String, ignoreCase: true),
            ["ShouldNotEndWith"] = new("DoesNotEndWith", 1, Receiver.String, ignoreCase: true),
            ["ShouldMatch"] = new("Matches", 1, Receiver.String),
            ["ShouldHaveSingleItem"] = new("HasCountOf", 0, Receiver.Collection, argument: "1"),
            ["ShouldBeUnique"] = new("HasDistinctItems", 0, Receiver.Collection),
            ["ShouldBeInOrder"] = new("IsInAscendingOrder", 0, Receiver.Collection),
            ["ShouldBeGreaterThan"] = new("IsGreaterThan", 1, Receiver.Comparable),
            ["ShouldBeGreaterThanOrEqualTo"] = new("IsGreaterThanOrEqualTo", 1, Receiver.Comparable),
            ["ShouldBeLessThan"] = new("IsLessThan", 1, Receiver.Comparable),
            ["ShouldBeLessThanOrEqualTo"] = new("IsLessThanOrEqualTo", 1, Receiver.Comparable),
            ["ShouldBePositive"] = new("IsPositive", 0, Receiver.Comparable),
            ["ShouldBeNegative"] = new("IsNegative", 0, Receiver.Comparable),
            ["ShouldThrow"] = new("Throws", 0, Receiver.Delegate),
            ["ShouldThrowAsync"] = new("Throws", 0, Receiver.Delegate),
            ["ShouldNotThrow"] = new("DoesNotThrow", 0, Receiver.Delegate),
            ["ShouldNotThrowAsync"] = new("DoesNotThrow", 0, Receiver.Delegate),
            // Should.Throw<T>(action) and the like: the static forms.
            ["Throw"] = new("Throws", 0, Receiver.Delegate),
            ["ThrowAsync"] = new("Throws", 0, Receiver.Delegate),
            ["NotThrow"] = new("DoesNotThrow", 0, Receiver.Delegate),
            ["NotThrowAsync"] = new("DoesNotThrow", 0, Receiver.Delegate),
        };

        /// <summary>Method names worth binding: a cheap first test before the semantic model.</summary>
        public static bool IsCandidateName(string name) => Fluent.ContainsKey(name) || Shouldly.ContainsKey(name);

        private static readonly HashSet<string> ReasonParameters = new(StringComparer.Ordinal) { "because", "customMessage" };

        // ---- planning ----

        public static MigrationPlan? TryCreate(ExpressionStatementSyntax statement, SemanticModel model, CancellationToken ct)
        {
            var expression = statement.Expression is AwaitExpressionSyntax awaited ? awaited.Expression : statement.Expression;
            if (expression is not InvocationExpressionSyntax last || last.Expression is not MemberAccessExpressionSyntax access
                || !IsCandidateName(access.Name.Identifier.ValueText))
                return null;
            if (model.GetSymbolInfo(last, ct).Symbol is not IMethodSymbol method) return null;

            return LibraryOf(method) switch
            {
                "Shouldly" => PlanShouldly(last, method, model, ct),
                { } library => PlanFluent(library, last, model, ct),
                null => null,
            };
        }

        private static string? LibraryOf(IMethodSymbol method)
        {
            var ns = method.ContainingNamespace?.ToDisplayString() ?? "";
            var root = ns.Split('.')[0];
            return root is "FluentAssertions" or "AwesomeAssertions" or "Shouldly" ? root : null;
        }

        // subject.Should().A(...).And.B(...): the steps are read from the last call back to Should().
        private static MigrationPlan? PlanFluent(string library, InvocationExpressionSyntax last, SemanticModel model,
            CancellationToken ct)
        {
            var calls = new List<(InvocationExpressionSyntax Call, SimpleNameSyntax Name, bool AndBefore)>();
            ExpressionSyntax current = last;
            ExpressionSyntax subject;
            while (true)
            {
                if (current is not InvocationExpressionSyntax call || call.Expression is not MemberAccessExpressionSyntax access
                    || model.GetSymbolInfo(call, ct).Symbol is not IMethodSymbol method || LibraryOf(method) != library)
                    return null;
                if (access.Name.Identifier.ValueText == "Should" && call.ArgumentList.Arguments.Count == 0)
                {
                    subject = access.Expression;
                    break;
                }

                var next = access.Expression;
                var andBefore = false;
                if (next is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "And" } and)
                {
                    next = and.Expression;
                    andBefore = true;
                }
                calls.Insert(0, (call, access.Name, andBefore));
                current = next;
            }

            if (calls.Count == 0 || calls[0].AndBefore || UsesLibrary(subject, model, ct)) return null;
            var subjectType = model.GetTypeInfo(subject, ct).Type;
            var steps = new List<Step>();
            ExpressionSyntax? because = null;
            foreach (var (call, name, andBefore) in calls)
            {
                if (!Fluent.TryGetValue(name.Identifier.ValueText, out var mapping) || !Fits(mapping.Receiver, subjectType))
                    return null;
                if (!SplitArguments(call, model, mapping.Second, skipFirst: false, out var values, out var reason, out var valueType, ct)
                    || values.Count != mapping.Values)
                    return null;
                // Contain(IEnumerable<T>) asks for every item of the argument.
                if (mapping.Catchy == "Contains" && IsCollection(subjectType) && IsCollection(valueType))
                    mapping = new Mapping("ContainsAll", 1, Receiver.Collection);
                if (reason is not null)
                {
                    if (because is not null) return null; // one reason for the whole chain
                    because = reason;
                }
                var typeArguments = TypeArgumentsOf(name, mapping, subjectType, model, call.SpanStart);
                steps.Add(new Step(mapping.Catchy, typeArguments, WithArgument(values, mapping), andBefore));
            }

            var subjectText = SubjectText(subject, subjectType, steps);
            return subjectText is null ? null : new MigrationPlan(library, subjectText, steps, because, ignoreCase: false);
        }

        // subject.ShouldX(...), Should.Throw<T>(action), action.ShouldThrow<T>(): one assertion, no chain.
        private static MigrationPlan? PlanShouldly(InvocationExpressionSyntax call, IMethodSymbol method, SemanticModel model,
            CancellationToken ct)
        {
            var access = (MemberAccessExpressionSyntax)call.Expression;
            var name = access.Identifier();
            if (!Shouldly.TryGetValue(name, out var mapping)) return null;

            ExpressionSyntax subject;
            var isStatic = method.ContainingType?.Name == "Should" && method.IsStatic && method.ReducedFrom is null;
            if (isStatic)
            {
                if (mapping.Receiver != Receiver.Delegate || call.ArgumentList.Arguments.Count == 0) return null;
                subject = call.ArgumentList.Arguments[0].Expression;
            }
            else
            {
                if (method.ReducedFrom is null) return null;
                subject = access.Expression;
            }

            // A lambda has no type of its own: Should.ThrowAsync(() => ...) makes it a Func<Task>.
            var subjectInfo = model.GetTypeInfo(subject, ct);
            var subjectType = subjectInfo.Type ?? subjectInfo.ConvertedType;
            var tolerance = name == "ShouldBe" && IsFloating(subjectType) ? "tolerance" : null;
            if (UsesLibrary(subject, model, ct)
                || !SplitArguments(call, model, tolerance, isStatic, out var values, out var because, out var valueType, ct))
                return null;

            // ShouldBe has a counterpart per subject: a sequence compares item by item, a number within a tolerance.
            if (name == "ShouldBe" && IsCollection(subjectType) && values.Count == 1)
                mapping = new Mapping("IsSequenceEqualTo", 1, Receiver.Collection);
            else if (name == "ShouldContain" && IsCollection(subjectType) && IsCollection(valueType))
                return null; // ShouldContain(IEnumerable<T>) does not exist; an item that is a sequence stays as written
            else if (tolerance is not null && values.Count == 2)
                mapping = new Mapping("IsCloseTo", 2, Receiver.Floating);
            if (!Fits(mapping.Receiver, subjectType) || values.Count != mapping.Values) return null;

            var typeArguments = TypeArgumentsOf(access.Name, mapping, subjectType, model, call.SpanStart);
            var steps = new List<Step> { new(mapping.Catchy, typeArguments, WithArgument(values, mapping), false) };
            var subjectText = SubjectText(subject, subjectType, steps);
            return subjectText is null
                ? null
                : new MigrationPlan("Shouldly", subjectText, steps, because, mapping.IgnoreCase && IsString(subjectType));
        }

        // The value arguments in parameter order and the reason message. False when an argument has no counterpart:
        // an options lambda, a comparer, becauseArgs, a case or order switch.
        private static bool SplitArguments(InvocationExpressionSyntax call, SemanticModel model, string? second, bool skipFirst,
            out List<ExpressionSyntax> values, out ExpressionSyntax? because, out ITypeSymbol? valueType, CancellationToken ct)
        {
            values = [];
            because = null;
            valueType = null;
            if (model.GetOperation(call, ct) is not IInvocationOperation operation) return false;

            var ordered = new List<(int Ordinal, ExpressionSyntax Value)>();
            var arguments = operation.Arguments.ToList();
            if (skipFirst && arguments.Count > 0) arguments.RemoveAt(0);
            foreach (var argument in arguments)
            {
                if (argument.Parameter is not { } parameter) return false;
                if (operation.TargetMethod.IsExtensionMethod && parameter.Ordinal == 0 && operation.Instance is null
                    && argument.Syntax is not ArgumentSyntax)
                    continue; // the receiver of an extension call
                var explicitSyntax = argument.Syntax as ArgumentSyntax;

                if (parameter.IsParams)
                {
                    // becauseArgs: nothing passed is the only form with a counterpart.
                    if (explicitSyntax is not null
                        || argument.Value is IArrayCreationOperation { Initializer.ElementValues.Length: > 0 })
                        return false;
                    continue;
                }
                if (explicitSyntax is null) continue; // an optional parameter left out
                if (ReasonParameters.Contains(parameter.Name))
                {
                    if (parameter.Type.SpecialType != SpecialType.System_String) return false;
                    because = explicitSyntax.Expression;
                    continue;
                }
                if (IsLambda(explicitSyntax.Expression) || UsesLibrary(explicitSyntax.Expression, model, ct)) return false;
                if (ordered.Count == 0 ? !IsValueParameter(parameter) : parameter.Name != second) return false;
                if (ordered.Count == 0) valueType = parameter.Type;
                ordered.Add((parameter.Ordinal, explicitSyntax.Expression));
            }

            values = [.. ordered.OrderBy(v => v.Ordinal).Select(v => v.Value)];
            return true;
        }

        private static List<ExpressionSyntax> WithArgument(List<ExpressionSyntax> values, Mapping mapping)
            => mapping.Argument is null ? values : [.. values, SyntaxFactory.ParseExpression(mapping.Argument)];

        private static bool IsLambda(ExpressionSyntax expression) => expression is AnonymousFunctionExpressionSyntax;

        // x.Should().NotBeNull().Which.Name.Should().Be(...): the subject is itself an assertion.
        private static bool UsesLibrary(ExpressionSyntax subject, SemanticModel model, CancellationToken ct)
            => subject.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>()
                .Any(i => model.GetSymbolInfo(i, ct).Symbol is IMethodSymbol m && LibraryOf(m) is not null);

        // A switch (ignoreOrder, a Case), a comparer or a configuration delegate changes how the assertion compares and
        // has no counterpart in the method; an expected value does.
        private static bool IsValueParameter(IParameterSymbol parameter)
        {
            var type = parameter.Type;
            if (type.SpecialType == SpecialType.System_Boolean || type.TypeKind is TypeKind.Enum or TypeKind.Delegate) return false;
            if (type.Name.Contains("Comparer") || type.Name == "Expression") return false;
            return !(type.Name.EndsWith("Options", StringComparison.Ordinal) || type.Name.Contains("CompareShould"));
        }

        // Throw<TException>() keeps its type argument as written; over a Func<Task<T>> or a Task<T>, Catchy's Throws names the
        // result type first. Other methods are written without their type arguments.
        private static string? TypeArgumentsOf(SimpleNameSyntax name, Mapping mapping, ITypeSymbol? subjectType,
            SemanticModel model, int position)
        {
            if (mapping.Catchy != "Throws" || name is not GenericNameSyntax generic) return null;
            var arguments = string.Join(", ", generic.TypeArgumentList.Arguments.Select(a => a.ToString()));
            return ResultOf(subjectType) is { } result
                ? $"<{result.ToMinimalDisplayString(model, position)}, {arguments}>"
                : $"<{arguments}>";
        }

        // T of a Task<T> or a Func<Task<T>>.
        private static ITypeSymbol? ResultOf(ITypeSymbol? type)
        {
            if (type is INamedTypeSymbol { DelegateInvokeMethod: { Parameters.Length: 0 } invoke }) type = invoke.ReturnType;
            return IsTaskLike(type) && type is INamedTypeSymbol { TypeArguments.Length: 1 } task ? task.TypeArguments[0] : null;
        }

        // The value for That(...): as written, or, for a synchronous delegate, a Func<Task> around it.
        private static string? SubjectText(ExpressionSyntax subject, ITypeSymbol? type, List<Step> steps)
        {
            var text = subject.WithoutTrivia().ToString();
            if (!steps.Any(s => s.Name is "Throws" or "DoesNotThrow")) return text;
            if (IsFuncOfTask(type)) return text;
            // Catchy's Throws over a task needs its result type; a Task without one is awaited through a Func<Task>.
            if (IsTaskLike(type))
                return ResultOf(type) is null && steps.Any(s => s.Name == "Throws") ? $"() => {text}" : text;

            // A synchronous delegate: Action or Func<T>.
            var invoke = (type as INamedTypeSymbol)?.DelegateInvokeMethod;
            if (subject is ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters.Count: 0 } lambda)
            {
                if (lambda.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword)) return null;
                return lambda.Body switch
                {
                    ThrowExpressionSyntax thrown => $"() => {{ throw {thrown.Expression.WithoutTrivia()}; }}",
                    ExpressionSyntax body => $"() => {{ {StatementOf(body)} return Task.CompletedTask; }}",
                    BlockSyntax block when !block.DescendantNodes().OfType<ReturnStatementSyntax>().Any()
                        => $"() => {{ {string.Concat(block.Statements.Select(s => s.WithoutTrivia().ToString() + " "))}return Task.CompletedTask; }}",
                    _ => null,
                };
            }
            if (invoke is null || subject is AnonymousFunctionExpressionSyntax) return null;
            var invocation = $"{text}()";
            return invoke.ReturnsVoid
                ? $"() => {{ {invocation}; return Task.CompletedTask; }}"
                : $"() => {{ _ = {invocation}; return Task.CompletedTask; }}";
        }

        // An expression body as a statement: calls, assignments and object creations stand alone, other values are discarded.
        private static string StatementOf(ExpressionSyntax body)
        {
            var text = body.WithoutTrivia().ToString();
            return body is InvocationExpressionSyntax or AssignmentExpressionSyntax or ObjectCreationExpressionSyntax
                or PostfixUnaryExpressionSyntax or PrefixUnaryExpressionSyntax
                ? text + ";"
                : $"_ = {text};";
        }

        // ---- receivers ----

        private static bool Fits(Receiver receiver, ITypeSymbol? type) => receiver switch
        {
            Receiver.Any => type is not null,
            Receiver.NotCollection => type is not null && (IsString(type) || !IsCollection(type)),
            Receiver.String => IsString(type),
            Receiver.Collection => IsCollection(type),
            Receiver.StringOrCollection => IsString(type) || IsCollection(type),
            Receiver.Bool => Unwrap(type)?.SpecialType == SpecialType.System_Boolean,
            Receiver.Comparable => IsComparable(Unwrap(type)),
            Receiver.Floating => IsFloating(type),
            Receiver.Delegate => type?.TypeKind == TypeKind.Delegate || IsTaskLike(type),
            _ => false,
        };

        private static ITypeSymbol? Unwrap(ITypeSymbol? type)
            => type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
                ? nullable.TypeArguments[0]
                : type;

        private static bool IsString(ITypeSymbol? type) => type?.SpecialType == SpecialType.System_String;

        private static bool IsCollection(ITypeSymbol? type)
            => type is not null && !IsString(type)
            && (type is IArrayTypeSymbol || type.AllInterfaces.Any(i => i.SpecialType == SpecialType.System_Collections_IEnumerable));

        private static bool IsFloating(ITypeSymbol? type)
            => Unwrap(type)?.SpecialType is SpecialType.System_Double or SpecialType.System_Single;

        private static bool IsComparable(ITypeSymbol? type)
            => type is not null && type.AllInterfaces.Any(i => i.Name == "IComparable"
                && i.ContainingNamespace?.ToDisplayString() == "System");

        private static bool IsTaskLike(ITypeSymbol? type)
            => type?.ContainingNamespace?.ToDisplayString() == "System.Threading.Tasks" && type.Name is "Task" or "ValueTask";

        private static bool IsFuncOfTask(ITypeSymbol? type)
            => type is INamedTypeSymbol { DelegateInvokeMethod: { Parameters.Length: 0 } invoke } && IsTaskLike(invoke.ReturnType);

        // ---- rendering ----

        /// <summary>The Catchy statement: <c>await {entry}.That(subject).Step(...).And().Step(...);</c>.</summary>
        public string Render(string entry)
        {
            var sb = new StringBuilder("await ").Append(entry).Append(".That(").Append(Subject).Append(')');
            foreach (var step in Steps)
            {
                if (step.AndBefore) sb.Append(".And()");
                sb.Append('.').Append(step.Name).Append(step.TypeArguments).Append('(')
                    .Append(string.Join(", ", step.Values.Select(v => v.WithoutTrivia().ToString()))).Append(')');
            }
            if (IgnoreCase) sb.Append(".IgnoringCase()");
            if (Because is not null) sb.Append(".Because(").Append(Because.WithoutTrivia()).Append(')');
            return sb.Append(';').ToString();
        }

        // ---- where await is possible ----

        /// <summary>How the enclosing function lets the statement be awaited.</summary>
        public static AwaitContext ContextOf(SyntaxNode node)
        {
            foreach (var ancestor in node.Ancestors())
            {
                switch (ancestor)
                {
                    case AnonymousFunctionExpressionSyntax lambda:
                        return lambda.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword) ? AwaitContext.Async : AwaitContext.None;
                    case LocalFunctionStatementSyntax local:
                        return local.Modifiers.Any(SyntaxKind.AsyncKeyword) ? AwaitContext.Async : AwaitContext.None;
                    case MethodDeclarationSyntax method:
                        if (method.Modifiers.Any(SyntaxKind.AsyncKeyword)) return AwaitContext.Async;
                        // A test method: void, with an attribute, so it can become async Task.
                        return method.ReturnType is PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.VoidKeyword }
                            && method.AttributeLists.Count > 0 && method.Body is not null
                            ? AwaitContext.MakeAsync
                            : AwaitContext.None;
                    case GlobalStatementSyntax:
                        return AwaitContext.Async;
                    case BaseMethodDeclarationSyntax:
                    case AccessorDeclarationSyntax:
                    case BasePropertyDeclarationSyntax:
                    case BaseFieldDeclarationSyntax:
                        return AwaitContext.None;
                }
            }
            return AwaitContext.None;
        }
    }

    internal enum AwaitContext { None, Async, MakeAsync }

    /// <summary>The Catchy entry the rewritten statement starts from, and the usings it needs.</summary>
    internal sealed class Entry(string text, bool addUsingStatic, bool addCatchy, bool addTasks)
    {
        public string Text { get; } = text;
        public bool AddUsingStatic { get; } = addUsingStatic;
        public bool AddCatchy { get; } = addCatchy;
        public bool AddTasks { get; } = addTasks;

        /// <summary>
        /// The entry in scope at <paramref name="position"/>: Check or Assert when a Catchy <c>using static</c> brings one,
        /// otherwise Check from <c>using static Catchy.StatelessAlias</c>, which the fix adds.
        /// </summary>
        public static Entry At(SemanticModel model, int position, bool needsTask)
        {
            var addCatchy = !model.LookupNamespacesAndTypes(position, name: "Asserter")
                .Any(s => s.ContainingNamespace?.ToDisplayString() == "Catchy");
            var addTasks = needsTask && !model.LookupNamespacesAndTypes(position, name: "Task")
                .Any(s => s.ContainingNamespace?.ToDisplayString() == "System.Threading.Tasks");

            foreach (var name in new[] { "Check", "Assert" })
            {
                var found = model.LookupSymbols(position, name: name);
                if (found.Length == 1 && found[0] is IPropertySymbol { IsStatic: true } property
                    && property.ContainingType.ContainingNamespace?.ToDisplayString() == "Catchy")
                    return new Entry(name, false, addCatchy, addTasks);
            }

            return model.LookupSymbols(position, name: "Check").IsEmpty
                ? new Entry("Check", true, addCatchy, addTasks)
                : new Entry("Catchy.StatelessAlias.Check", false, addCatchy, addTasks);
        }
    }

    internal static class SyntaxExtensions
    {
        public static string Identifier(this MemberAccessExpressionSyntax access) => access.Name.Identifier.ValueText;
    }
}
