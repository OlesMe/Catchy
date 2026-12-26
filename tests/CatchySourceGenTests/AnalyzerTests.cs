using System.Collections.Immutable;
using Catchy;
using Catchy.Analyzers.CodeFixes;
using Catchy.Analyzers.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using static Catchy.StatelessAlias;

namespace CatchySourceGenTests
{
    /// <summary>CATCHY003 and its code fix, on compilations against Catchy.</summary>
    public class AnalyzerTests
    {
        private const string Usings = """
            using System.Collections;
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using Catchy;
            using static Catchy.StatelessAlias;

            """;

        private const string Types = """

            class Both : IEnumerable<int>, IAsyncEnumerable<int>
            {
                public IEnumerator<int> GetEnumerator() => null!;
                IEnumerator IEnumerable.GetEnumerator() => null!;
                public IAsyncEnumerator<int> GetAsyncEnumerator(System.Threading.CancellationToken ct = default) => null!;
            }
            """;

        private static string InMethod(string body) => Usings + $$"""
            static class C
            {
                static async IAsyncEnumerable<int> Read() { await Task.Yield(); yield return 1; }
                static async Task M()
                {
                    {{body}}
                }
            }
            """ + Types;

        [Test]
        public async Task An_async_sequence_passed_as_it_is_is_reported()
        {
            var diagnostics = await AnalyzeAsync(InMethod("await Check.That(Read()).IsNotNull();"));

            await Check.That(diagnostics.Select(d => d.Id)).IsSequenceEqualTo(["CATCHY003"]);
            await Check.That(diagnostics[0].GetMessage(System.Globalization.CultureInfo.InvariantCulture)).Contains("That(() => Read())");
        }

        [Test]
        public async Task The_object_entry_with_a_type_argument_is_reported_too()
        {
            var diagnostics = await AnalyzeAsync(InMethod("await Check.That<object>(Read()).IsNotNull();"));

            await Check.That(diagnostics.Select(d => d.Id)).IsSequenceEqualTo(["CATCHY003"]);
        }

        [Test]
        [Arguments("await Check.That(() => Read()).HasCountOf(1);")]
        [Arguments("await Check.That(Read).HasCountOf(1);")]
        [Arguments("await Check.That(new Both()).HasCountOf(1);")]
        [Arguments("await Check.That(new List<int>()).IsEmpty();")]
        [Arguments("await Check.That(\"text\").IsNotEmpty();")]
        public async Task Other_entries_are_not_reported(string statement)
        {
            var diagnostics = await AnalyzeAsync(InMethod(statement));

            await Check.That(diagnostics.Select(d => d.Id)).IsEmpty();
        }

        [Test]
        public async Task The_fix_passes_a_function()
        {
            var fixedSource = await FixAsync(InMethod("await Check.That(Read()).IsNotNull();"));

            await Check.That(fixedSource).Contains("await Check.That(() => Read()).IsNotNull();");
            await Check.That((await AnalyzeAsync(fixedSource)).Select(d => d.Id)).IsEmpty();
        }

        // ---- helpers ----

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

            return await compilation.WithAnalyzers([new AsyncEnumerableEntryAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        }

        private static async Task<string> FixAsync(string source)
        {
            using var workspace = new AdhocWorkspace();
            var project = workspace.AddProject(ProjectInfo.Create(ProjectId.CreateNewId(), VersionStamp.Default, "Probe", "Probe",
                LanguageNames.CSharp,
                compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable),
                parseOptions: new CSharpParseOptions(LanguageVersion.Latest),
                metadataReferences: References));
            var document = workspace.AddDocument(project.Id, "Probe.cs", SourceText.From(source));

            var diagnostic = (await AnalyzeAsync(source)).Single();
            var actions = new List<CodeAction>();
            var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None);
            await new AsyncEnumerableEntryCodeFix().RegisterCodeFixesAsync(context);

            var operations = await actions.Single().GetOperationsAsync(CancellationToken.None);
            var changed = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution.GetDocument(document.Id)!;
            return (await changed.GetTextAsync()).ToString();
        }
    }
}
