using System.Collections.Immutable;
using Catchy;
using Catchy.Analyzers.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using static Catchy.StatelessAlias;

namespace CatchySourceGenTests
{
    /// <summary>CATCHY001: a chain that is never awaited, including one dropped by a lambda that returns nothing.</summary>
    public class AwaitAnalyzerTests
    {
        private static string InMethod(string body) => $$"""
            using System;
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using Catchy;
            using static Catchy.StatelessAlias;

            static class C
            {
                static void Each(Action<int> inspect) { }
                static async Task M()
                {
                    var items = new List<int> { 1 };
                    {{body}}
                }
            }
            """;

        [Test]
        [Arguments("Check.That(1).Is(1);")]
        [Arguments("Each(x => Check.That(x).Is(1));")]
        [Arguments("items.ForEach(x => Check.That(x).Is(1));")]
        public async Task An_unawaited_chain_is_reported(string statement)
        {
            var diagnostics = await AnalyzeAsync(InMethod(statement));

            await Check.That(diagnostics.Select(d => d.Id)).IsSequenceEqualTo(["CATCHY001"]);
        }

        [Test]
        [Arguments("await Check.That(1).Is(1);")]
        [Arguments("await Check.That(items).SatisfyRespectively(async x => await Check.That(x).Is(1));")]
        [Arguments("Func<int, Task> inspect = async x => await Check.That(x).Is(1);")]
        [Arguments("Func<ValueAssertions<int>> chain = () => Check.That(1).Is(1);")]
        public async Task An_awaited_or_returned_chain_is_not_reported(string statement)
        {
            var diagnostics = await AnalyzeAsync(InMethod(statement));

            await Check.That(diagnostics.Select(d => d.Id)).IsEmpty();
        }

        private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source)
        {
            var compilation = CSharpCompilation.Create("Probe",
                [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Latest))],
                References, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

            var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
            if (errors.Count > 0) throw new InvalidOperationException("Probe does not compile:\n" + string.Join("\n", errors));

            return await compilation.WithAnalyzers([new AssertionAwaitAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        }

        private static readonly MetadataReference[] References =
            [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                .Select(path => MetadataReference.CreateFromFile(path)),
            MetadataReference.CreateFromFile(typeof(Catchy.ValueAssertions<>).Assembly.Location)];
    }
}
