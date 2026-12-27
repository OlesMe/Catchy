using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Catchy.Analyzers.Generators
{
    /// <summary>
    /// Type shapes: the members deep equality compares and the formatter prints, registered at compile time for the types
    /// passed where an assertion marks a parameter or type parameter [ComparedByMembers], and for the types the assembly
    /// names with [assembly: ComparedByMembers(typeof(X))]. Members' types are followed: nested objects, collection items,
    /// key-value pairs and tuples. NativeAOT has no other source for them; under JIT they replace reflection. Shipped in the
    /// Catchy package, so it runs wherever Catchy is referenced.
    /// </summary>
    [Generator(LanguageNames.CSharp)]
    public sealed class TypeShapeGenerator : IIncrementalGenerator
    {
        private const string ComparedByMembersAttributeFqn = "Catchy.ComparedByMembersAttribute";

        /// <summary>One registration statement; <see cref="Key"/> identifies the type.</summary>
        private sealed record TypeShapeModel(string Key, string Code);

        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var fromCalls = context.SyntaxProvider
                .CreateSyntaxProvider(
                    predicate: static (node, _) => node is InvocationExpressionSyntax,
                    transform: static (ctx, ct) => ShapesAtCallSite(ctx, ct))
                .SelectMany(static (shapes, _) => shapes);

            var fromAssembly = context.CompilationProvider
                .Select(static (compilation, _) => ShapesFromAssemblyAttributes(compilation));

            var all = fromCalls.Collect().Combine(fromAssembly);
            context.RegisterSourceOutput(all, static (spc, pair) => EmitTypeShapes(spc, pair.Left.AddRange(pair.Right)));
        }

        private static bool IsComparedByMembers(ISymbol symbol)
            => symbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == ComparedByMembersAttributeFqn);

        private static bool MarksAnything(IMethodSymbol method)
        {
            var definition = (method.ReducedFrom ?? method).OriginalDefinition;
            return definition.TypeParameters.Any(IsComparedByMembers) || definition.Parameters.Any(IsComparedByMembers);
        }

        private static ImmutableArray<TypeShapeModel> ShapesAtCallSite(GeneratorSyntaxContext ctx, CancellationToken ct)
        {
            // The symbol first: most calls mark nothing, and binding the whole operation costs more.
            if (ctx.SemanticModel.GetSymbolInfo(ctx.Node, ct).Symbol is not IMethodSymbol method || !MarksAnything(method)
                || ctx.SemanticModel.GetOperation(ctx.Node, ct) is not IInvocationOperation invocation)
                return [];
            var target = invocation.TargetMethod;
            var definition = target.OriginalDefinition;
            var roots = new List<ITypeSymbol>();

            foreach (var tp in definition.TypeParameters)
                if (IsComparedByMembers(tp) && tp.Ordinal < target.TypeArguments.Length)
                    roots.Add(target.TypeArguments[tp.Ordinal]);

            foreach (var argument in invocation.Arguments)
            {
                if (argument.Parameter is not { } parameter || !IsComparedByMembers(parameter.OriginalDefinition)) continue;
                var value = argument.Value;
                while (value is IConversionOperation { IsImplicit: true } conversion) value = conversion.Operand;
                if (value.Type is { } type) roots.Add(type);
            }

            return roots.Count == 0 ? [] : new ShapeWalker(ctx.SemanticModel.Compilation).Walk(roots, ct);
        }

        private static ImmutableArray<TypeShapeModel> ShapesFromAssemblyAttributes(Compilation compilation)
        {
            var roots = compilation.Assembly.GetAttributes()
                .Where(a => a.AttributeClass?.ToDisplayString() == ComparedByMembersAttributeFqn)
                .Select(a => a.ConstructorArguments.Length == 1 ? a.ConstructorArguments[0].Value as ITypeSymbol : null)
                .Where(t => t is not null)
                .Select(t => t!)
                .ToList();
            return roots.Count == 0 ? [] : new ShapeWalker(compilation).Walk(roots, CancellationToken.None);
        }

        private static void EmitTypeShapes(SourceProductionContext spc, ImmutableArray<TypeShapeModel> shapes)
        {
            var unique = shapes
                .GroupBy(s => s.Key, StringComparer.Ordinal)
                .Select(g => g.First())
                .OrderBy(s => s.Key, StringComparer.Ordinal)
                .ToList();
            if (unique.Count == 0) return;

            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("#nullable enable");
            sb.AppendLine("namespace Catchy.Generated");
            sb.AppendLine("{");
            sb.AppendLine("    internal static class CatchyTypeShapes");
            sb.AppendLine("    {");
            sb.AppendLine("        [global::System.Runtime.CompilerServices.ModuleInitializer]");
            sb.AppendLine("        internal static void Register()");
            sb.AppendLine("        {");
            foreach (var shape in unique) sb.Append(shape.Code);
            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            spc.AddSource("Catchy.TypeShapes.g.cs", sb.ToString());
        }

        /// <summary>Follows the types reachable from the roots and builds the shape of each one deep equality walks.</summary>
        private sealed class ShapeWalker(Compilation compilation)
        {
            private const string Shapes = "global::Catchy.Sdk.TypeShapes";

            private readonly HashSet<ITypeSymbol> _seen = new(SymbolEqualityComparer.Default);
            private readonly List<TypeShapeModel> _shapes = [];

            private static readonly SymbolDisplayFormat FullName = SymbolDisplayFormat.FullyQualifiedFormat
                .WithMiscellaneousOptions(SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions
                    & ~SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

            public ImmutableArray<TypeShapeModel> Walk(IEnumerable<ITypeSymbol> roots, CancellationToken ct)
            {
                foreach (var root in roots)
                {
                    ct.ThrowIfCancellationRequested();
                    Visit(root);
                }
                return [.. _shapes];
            }

            private void Visit(ITypeSymbol? type)
            {
                if (type is null || type.TypeKind is TypeKind.Error or TypeKind.Dynamic or TypeKind.Pointer
                        or TypeKind.FunctionPointer or TypeKind.Delegate or TypeKind.TypeParameter)
                    return;
                type = type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
                if (!_seen.Add(type)) return;

                if (type is IArrayTypeSymbol array) { Visit(array.ElementType); return; }
                if (type is not INamedTypeSymbol named || ContainsTypeParameter(named)) return;
                if (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T) { Visit(named.TypeArguments[0]); return; }
                if (named.SpecialType != SpecialType.None || named.TypeKind == TypeKind.Enum) return;

                // A collection is compared item by item, never member by member.
                var items = ItemTypes(named);
                if (items.Count > 0 || named.AllInterfaces.Any(i => i.SpecialType == SpecialType.System_Collections_IEnumerable))
                {
                    foreach (var item in items) Visit(item);
                    return;
                }

                // Other BCL values compare with Equals; key-value pairs and tuples hold values of their own.
                if (IsSystem(named) && !IsContainer(named)) return;
                if (named.TypeKind is TypeKind.Interface || named.IsAbstract || named.IsStatic || named.IsRefLikeType
                    || named.IsFileLocal) return;
                if (!compilation.IsSymbolAccessibleWithin(named, compilation.Assembly)) return;

                var members = Members(named);
                if (named.IsAnonymousType)
                {
                    var prototype = Prototype(named);
                    if (prototype is null) { VisitMembers(members); return; }
                    AddShape(AnonymousKey(named), $"{Shapes}.For({prototype}, printsMembers: true)", members);
                }
                else
                {
                    AddShape(named.ToDisplayString(FullName),
                        $"{Shapes}.For<{named.ToDisplayString(FullName)}>(printsMembers: {(PrintsMembers(named) ? "true" : "false")})",
                        members);
                }
                VisitMembers(members);
            }

            private void VisitMembers(List<(string Name, ITypeSymbol Type)> members)
            {
                foreach (var (_, memberType) in members) Visit(memberType);
            }

            private void AddShape(string key, string start, List<(string Name, ITypeSymbol Type)> members)
            {
                var sb = new StringBuilder();
                sb.Append("            ").Append(start);
                foreach (var (name, _) in members)
                    sb.AppendLine().Append("                .Member(\"").Append(name).Append("\", x => x.@").Append(name).Append(')');
                sb.AppendLine().AppendLine("                .Register();");
                _shapes.Add(new TypeShapeModel(key, sb.ToString()));
            }

            // Public readable instance properties (a value tuple: its public fields), most derived first, once per name.
            private static List<(string Name, ITypeSymbol Type)> Members(INamedTypeSymbol type)
            {
                var result = new List<(string, ITypeSymbol)>();
                var names = new HashSet<string>(StringComparer.Ordinal);
                if (type.IsTupleType)
                {
                    foreach (var field in (type.TupleUnderlyingType ?? type).GetMembers().OfType<IFieldSymbol>())
                        if (field.DeclaredAccessibility == Accessibility.Public && !field.IsStatic && names.Add(field.Name))
                            result.Add((field.Name, field.Type));
                    return result;
                }
                for (var t = type; t is not null && t.SpecialType != SpecialType.System_Object && t.SpecialType != SpecialType.System_ValueType; t = t.BaseType)
                {
                    foreach (var property in t.GetMembers().OfType<IPropertySymbol>())
                    {
                        if (property.IsStatic || property.IsIndexer || property.DeclaredAccessibility != Accessibility.Public
                            || property.GetMethod is not { DeclaredAccessibility: Accessibility.Public }
                            || property.Type.IsRefLikeType || property.Type.TypeKind == TypeKind.Pointer
                            || !names.Add(property.Name))
                            continue;
                        result.Add((property.Name, property.Type));
                    }
                }
                return result;
            }

            private static List<ITypeSymbol> ItemTypes(INamedTypeSymbol type)
            {
                var all = type.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T
                    ? [type]
                    : type.AllInterfaces.Where(i => i.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T);
                return [.. all.Select(i => i.TypeArguments[0])];
            }

            private static bool IsSystem(INamedTypeSymbol type)
            {
                var ns = type.ContainingNamespace?.ToDisplayString() ?? "";
                return ns == "System" || ns.StartsWith("System.", StringComparison.Ordinal);
            }

            private static bool IsContainer(INamedTypeSymbol type)
                => type.IsTupleType
                || type.OriginalDefinition.ToDisplayString() == "System.Collections.Generic.KeyValuePair<TKey, TValue>"
                || (type.ContainingNamespace?.ToDisplayString() == "System" && type.Name is "Tuple" or "ValueTuple" && type.IsGenericType);

            private static bool ContainsTypeParameter(ITypeSymbol type) => type switch
            {
                ITypeParameterSymbol => true,
                IArrayTypeSymbol a => ContainsTypeParameter(a.ElementType),
                INamedTypeSymbol n => n.TypeArguments.Any(ContainsTypeParameter)
                    || (n.ContainingType is { } c && ContainsTypeParameter(c)),
                _ => false,
            };

            // A type whose ToString is object's, ValueType's or the one the compiler writes for a record has no text of
            // its own.
            private static bool PrintsMembers(INamedTypeSymbol type)
            {
                for (var t = type; t is not null; t = t.BaseType)
                {
                    if (t.SpecialType is SpecialType.System_Object or SpecialType.System_ValueType) return true;
                    var toString = t.GetMembers("ToString").OfType<IMethodSymbol>()
                        .FirstOrDefault(m => m.Parameters.Length == 0 && m.IsOverride);
                    if (toString is not null) return toString.IsImplicitlyDeclared;
                }
                return true;
            }

            private static string AnonymousKey(INamedTypeSymbol type)
                => "<anonymous>{" + string.Join(", ", Members(type).Select(m => m.Name + ": " + m.Type.ToDisplayString(FullName))) + "}";

            // An expression of exactly this type. An anonymous type has no name: an anonymous object with the same members
            // in the same order is the same type. Null when the type cannot be written that way.
            private string? Prototype(ITypeSymbol type)
            {
                if (!ContainsAnonymous(type))
                    return compilation.IsSymbolAccessibleWithin(type, compilation.Assembly) ? $"default({type.ToDisplayString(FullName)})" : null;
                if (type is INamedTypeSymbol { IsAnonymousType: true } anonymous)
                {
                    var parts = new List<string>();
                    foreach (var (name, memberType) in Members(anonymous))
                    {
                        var value = Prototype(memberType);
                        if (value is null) return null;
                        parts.Add($"@{name} = {value}");
                    }
                    return "new { " + string.Join(", ", parts) + " }";
                }
                if (type is IArrayTypeSymbol { Rank: 1 } array)
                    return Prototype(array.ElementType) is { } element ? $"new[] {{ {element} }}" : null;
                if (type is INamedTypeSymbol { TypeArguments.Length: 1 } generic
                    && generic.OriginalDefinition.ToDisplayString() is var definition
                    && SequenceHelpers.TryGetValue(definition, out var helper))
                    return Prototype(generic.TypeArguments[0]) is { } item ? $"{Shapes}.{helper}({item})" : null;
                return null;
            }

            private static readonly Dictionary<string, string> SequenceHelpers = new(StringComparer.Ordinal)
            {
                ["System.Collections.Generic.IEnumerable<T>"] = "Sequence",
                ["System.Collections.Generic.IReadOnlyList<T>"] = "ReadOnlyList",
                ["System.Collections.Generic.List<T>"] = "List",
            };

            private static bool ContainsAnonymous(ITypeSymbol type) => type switch
            {
                INamedTypeSymbol { IsAnonymousType: true } => true,
                IArrayTypeSymbol a => ContainsAnonymous(a.ElementType),
                INamedTypeSymbol n => n.TypeArguments.Any(ContainsAnonymous),
                _ => false,
            };
        }
    }
}
