using System.Collections.Immutable;
using Catchy;
using Catchy.Analyzers.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using static Catchy.StatelessAlias;

namespace CatchySourceGenTests
{
    /// <summary>CATCHY002: the ambient soft entry inside detached async code, for That and Holds.</summary>
    public class AmbientSoftAnalyzerTests
    {
        private static string InMethod(string body) => $$"""
            using System.Threading.Tasks;
            using Catchy;
            using static Catchy.AmbientSoft;

            static class C
            {
                static int count = 1;
                static async Task M()
                {
                    {{body}}
                }
            }
            """;

        [Test]
        [Arguments("await Task.Run(async () => await Verify.That(count).Is(1));")]
        [Arguments("await Task.Run(async () => await Verify.Holds(() => count == 1));")]
        public async Task An_ambient_soft_chain_in_Task_Run_is_reported(string statement)
        {
            var diagnostics = await AnalyzeAsync(InMethod(statement));

            await Check.That(diagnostics.Select(d => d.Id)).IsSequenceEqualTo(["CATCHY002"]);
        }

        [Test]
        [Arguments("await Verify.That(count).Is(1);")]
        [Arguments("await Verify.Holds(() => count == 1);")]
        public async Task An_ambient_soft_chain_in_the_test_itself_is_not_reported(string statement)
        {
            var diagnostics = await AnalyzeAsync(InMethod(statement));

            await Check.That(diagnostics).IsEmpty();
        }

        private static readonly ImmutableArray<MetadataReference> References =
        [
            .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                .Select(p => MetadataReference.CreateFromFile(p)),
            MetadataReference.CreateFromFile(typeof(Asserter).Assembly.Location),
        ];

        private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source)
        {
            var compilation = CSharpCompilation.Create("Probe",
                [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Latest))],
                References, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

            var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
            if (errors.Count > 0) throw new InvalidOperationException("Probe does not compile:\n" + string.Join("\n", errors));

            return await compilation.WithAnalyzers([new AssertionAwaitAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        }
    }
}
