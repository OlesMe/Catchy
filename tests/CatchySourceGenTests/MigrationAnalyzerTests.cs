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
    /// <summary>CATCHY004 and its code fix, against stand-ins for the FluentAssertions and Shouldly surfaces.</summary>
    public class MigrationAnalyzerTests
    {
        // The parts of the two libraries the tests call, with their parameter names.
        private const string Libraries = """

            namespace FluentAssertions
            {
                using System;
                using System.Collections.Generic;
                using System.Threading.Tasks;

                public class AndConstraint<T> { public T And => default!; }
                public enum OccurrenceConstraint { Once }
                public class EquivalencyOptions<T> { }

                public class ObjectAssertions
                {
                    public AndConstraint<ObjectAssertions> Be(object? expected, string because = "", params object[] becauseArgs) => new();
                    public AndConstraint<ObjectAssertions> NotBeNull(string because = "", params object[] becauseArgs) => new();
                    public AndConstraint<ObjectAssertions> BeEquivalentTo<TExpectation>(TExpectation expectation, string because = "", params object[] becauseArgs) => new();
                    public AndConstraint<ObjectAssertions> BeEquivalentTo<TExpectation>(TExpectation expectation,
                        Func<EquivalencyOptions<TExpectation>, EquivalencyOptions<TExpectation>> config, string because = "", params object[] becauseArgs) => new();
                }
                public class StringAssertions
                {
                    public AndConstraint<StringAssertions> Be(string? expected, string because = "", params object[] becauseArgs) => new();
                    public AndConstraint<StringAssertions> Contain(string expected, string because = "", params object[] becauseArgs) => new();
                    public AndConstraint<StringAssertions> Contain(string expected, OccurrenceConstraint occurrence, string because = "", params object[] becauseArgs) => new();
                    public AndConstraint<StringAssertions> StartWith(string expected, string because = "", params object[] becauseArgs) => new();
                    public AndConstraint<StringAssertions> NotBeNullOrEmpty(string because = "", params object[] becauseArgs) => new();
                    public AndConstraint<StringAssertions> HaveLength(int expected, string because = "", params object[] becauseArgs) => new();
                }
                public class BooleanAssertions
                {
                    public AndConstraint<BooleanAssertions> BeTrue(string because = "", params object[] becauseArgs) => new();
                }
                public class NumericAssertions<T>
                {
                    public AndConstraint<NumericAssertions<T>> Be(T expected, string because = "", params object[] becauseArgs) => new();
                    public AndConstraint<NumericAssertions<T>> BeGreaterThan(T expected, string because = "", params object[] becauseArgs) => new();
                }
                public static class NumericAssertionsExtensions
                {
                    public static AndConstraint<NumericAssertions<double>> BeApproximately(this NumericAssertions<double> parent,
                        double expectedValue, double precision, string because = "", params object[] becauseArgs) => new();
                }
                public class GenericCollectionAssertions<T>
                {
                    public AndConstraint<GenericCollectionAssertions<T>> HaveCount(int expected, string because = "", params object[] becauseArgs) => new();
                    public AndConstraint<GenericCollectionAssertions<T>> Contain(T expected, string because = "", params object[] becauseArgs) => new();
                    public AndConstraint<GenericCollectionAssertions<T>> Contain(IEnumerable<T> expected, string because = "", params object[] becauseArgs) => new();
                    public AndConstraint<GenericCollectionAssertions<T>> NotBeEmpty(string because = "", params object[] becauseArgs) => new();
                    public AndConstraint<GenericCollectionAssertions<T>> Equal(IEnumerable<T> expected, string because = "", params object[] becauseArgs) => new();
                }
                public class NonGenericCollectionAssertions
                {
                    public AndConstraint<NonGenericCollectionAssertions> HaveCount(int expected, string because = "", params object[] becauseArgs) => new();
                }
                public class ExceptionAssertions<TException> where TException : Exception
                {
                    public ExceptionAssertions<TException> WithMessage(string expectedWildcardPattern, string because = "", params object[] becauseArgs) => this;
                }
                public class ActionAssertions
                {
                    public ExceptionAssertions<TException> Throw<TException>(string because = "", params object[] becauseArgs) where TException : Exception => new();
                    public void NotThrow(string because = "", params object[] becauseArgs) { }
                }
                public class AsyncFunctionAssertions
                {
                    public Task<ExceptionAssertions<TException>> ThrowAsync<TException>(string because = "", params object[] becauseArgs) where TException : Exception
                        => Task.FromResult(new ExceptionAssertions<TException>());
                }
                public static class AssertionExtensions
                {
                    public static ObjectAssertions Should(this object? actualValue) => new();
                    public static StringAssertions Should(this string? actualValue) => new();
                    public static BooleanAssertions Should(this bool actualValue) => new();
                    public static NumericAssertions<int> Should(this int actualValue) => new();
                    public static NonGenericCollectionAssertions Should(this System.Collections.IEnumerable actualValue) => new();
                    public static NumericAssertions<double> Should(this double actualValue) => new();
                    public static GenericCollectionAssertions<T> Should<T>(this IEnumerable<T>? actualValue) => new();
                    public static ActionAssertions Should(this Action action) => new();
                    public static AsyncFunctionAssertions Should(this Func<Task> action) => new();
                    public static AsyncFunctionAssertions Should<T>(this Func<Task<T>> action) => new();
                }
            }

            namespace Shouldly
            {
                using System;
                using System.Collections.Generic;
                using System.Threading.Tasks;

                public enum Case { Sensitive, Insensitive }

                public static class ShouldBeTestExtensions
                {
                    public static void ShouldBe<T>(this T actual, T expected, string? customMessage = null) { }
                    public static void ShouldBe<T>(this IEnumerable<T>? actual, IEnumerable<T>? expected, bool ignoreOrder = false) { }
                    public static void ShouldBe(this double actual, double expected, double tolerance, string? customMessage = null) { }
                    public static void ShouldBeTrue(this bool actual, string? customMessage = null) { }
                    public static void ShouldNotBeNull<T>(this T? actual, string? customMessage = null) where T : class { }
                }
                public static class ShouldBeStringTestExtensions
                {
                    public static void ShouldContain(this string? actual, string expected, Case caseSensitivity = Case.Insensitive, string? customMessage = null) { }
                    public static void ShouldStartWith(this string? actual, string expected, string? customMessage = null, Case caseSensitivity = Case.Insensitive) { }
                }
                public static class ShouldBeEnumerableTestExtensions
                {
                    public static void ShouldContain<T>(this IEnumerable<T> actual, T expected, string? customMessage = null) { }
                    public static T ShouldHaveSingleItem<T>(this IEnumerable<T>? actual, string? customMessage = null) => default!;
                }
                public static class ShouldThrowExtensions
                {
                    public static TException ShouldThrow<TException>(this Action actual, string? customMessage = null) where TException : Exception => default!;
                    public static TException ShouldThrow<TException>(this Task actual, string? customMessage = null) where TException : Exception => default!;
                }
                public static class Should
                {
                    public static TException Throw<TException>(Action actual, string? customMessage = null) where TException : Exception => default!;
                    public static Task<TException> ThrowAsync<TException>(Func<Task> actual, string? customMessage = null) where TException : Exception
                        => Task.FromResult<TException>(default!);
                }
            }
            """;

        private const string Header = """
            using System;
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using FluentAssertions;
            using Shouldly;

            """;

        // The method is void unless the body already awaits, as a test method written for the other library is.
        private static string InTest(string body, string usings = Header) => usings + $$"""
            sealed class TestAttribute : Attribute { }

            class Order { public int Id { get; set; } }

            static class Tests
            {
                static int count = 2;
                static string name = "Ada";
                static bool ok = true;
                static double ratio = 0.5;
                static Order order = new();
                static List<int> items = [1, 2];
                static Action act = () => { };
                static Func<Task> work = () => Task.CompletedTask;
                static Func<Task<int>> compute = () => Task.FromResult(1);
                static Task pending = Task.CompletedTask;
                static System.Collections.ArrayList legacy = new() { 1, 2 };
                static void Run() { }

                [Test]
                public static {{(body.Contains("await ") ? "async Task" : "void")}} Scenario()
                {
                    {{body}}
                }

                public static void NotATest()
                {
                    count.Should().Be(2);
                }
            }
            """ + Libraries;

        [Test]
        [Arguments("count.Should().Be(2);", "await Check.That(count).Is(2);")]
        [Arguments("count.Should().Be(2, \"two orders\");", "await Check.That(count).Is(2).Because(\"two orders\");")]
        [Arguments("count.Should().BeGreaterThan(1).And.Be(2);", "await Check.That(count).IsGreaterThan(1).And().Is(2);")]
        [Arguments("order.Should().NotBeNull();", "await Check.That(order).IsNotNull();")]
        [Arguments("order.Should().BeEquivalentTo(new Order());", "await Check.That(order).IsEquivalentTo(new Order());")]
        [Arguments("name.Should().StartWith(\"A\").And.HaveLength(3);", "await Check.That(name).StartsWith(\"A\").And().HasLength(3);")]
        [Arguments("name.Should().NotBeNullOrEmpty();", "await Check.That(name).IsNotNullOrEmpty();")]
        [Arguments("ok.Should().BeTrue();", "await Check.That(ok).IsTrue();")]
        [Arguments("ratio.Should().BeApproximately(0.5, 0.01);", "await Check.That(ratio).IsCloseTo(0.5, 0.01);")]
        [Arguments("items.Should().HaveCount(2).And.Contain(1);", "await Check.That(items).HasCountOf(2).And().Contains(1);")]
        [Arguments("items.Should().Contain(new[] { 1, 2 });", "await Check.That(items).ContainsAll(new[] { 1, 2 });")]
        [Arguments("items.Should().Equal(new[] { 1, 2 });", "await Check.That(items).IsSequenceEqualTo(new[] { 1, 2 });")]
        [Arguments("act.Should().Throw<InvalidOperationException>();",
            "await Check.That(() => { act(); return Task.CompletedTask; }).Throws<InvalidOperationException>();")]
        [Arguments("((Action)(() => Run())).Should().NotThrow();",
            "await Check.That(() => { ((Action)(() => Run()))(); return Task.CompletedTask; }).DoesNotThrow();")]
        [Arguments("await work.Should().ThrowAsync<TimeoutException>();", "await Check.That(work).Throws<TimeoutException>();")]
        [Arguments("count.ShouldBe(2);", "await Check.That(count).Is(2);")]
        [Arguments("count.ShouldBe(2, \"two orders\");", "await Check.That(count).Is(2).Because(\"two orders\");")]
        [Arguments("ratio.ShouldBe(0.5, 0.01);", "await Check.That(ratio).IsCloseTo(0.5, 0.01);")]
        [Arguments("items.ShouldBe(new[] { 1, 2 });", "await Check.That(items).IsSequenceEqualTo(new[] { 1, 2 });")]
        [Arguments("name.ShouldContain(\"d\");", "await Check.That(name).Contains(\"d\").IgnoringCase();")]
        [Arguments("name.ShouldStartWith(\"A\");", "await Check.That(name).StartsWith(\"A\").IgnoringCase();")]
        [Arguments("items.ShouldContain(1);", "await Check.That(items).Contains(1);")]
        [Arguments("items.ShouldHaveSingleItem();", "await Check.That(items).HasCountOf(1);")]
        [Arguments("order.ShouldNotBeNull();", "await Check.That(order).IsNotNull();")]
        [Arguments("Should.Throw<InvalidOperationException>(() => Run());",
            "await Check.That(() => { Run(); return Task.CompletedTask; }).Throws<InvalidOperationException>();")]
        [Arguments("Should.Throw<InvalidOperationException>(() => throw new InvalidOperationException());",
            "await Check.That(() => { throw new InvalidOperationException(); }).Throws<InvalidOperationException>();")]
        [Arguments("await Should.ThrowAsync<TimeoutException>(work);", "await Check.That(work).Throws<TimeoutException>();")]
        [Arguments("await compute.Should().ThrowAsync<TimeoutException>();", "await Check.That(compute).Throws<int, TimeoutException>();")]
        [Arguments("await Should.ThrowAsync<TimeoutException>(() => work());", "await Check.That(() => work()).Throws<TimeoutException>();")]
        [Arguments("pending.ShouldThrow<TimeoutException>();", "await Check.That(() => pending).Throws<TimeoutException>();")]
        [Arguments("act.ShouldThrow<InvalidOperationException>();",
            "await Check.That(() => { act(); return Task.CompletedTask; }).Throws<InvalidOperationException>();")]
        public async Task A_statement_with_a_counterpart_is_rewritten(string statement, string expected)
        {
            var source = InTest(statement);

            var diagnostics = await AnalyzeAsync(source);
            await Check.That(diagnostics.Select(d => d.Id)).IsSequenceEqualTo(["CATCHY004"]);
            await Check.That(diagnostics[0].GetMessage(System.Globalization.CultureInfo.InvariantCulture)).Contains(expected);

            var fixedSource = await FixAsync(source, source.IndexOf(statement, StringComparison.Ordinal));
            await Check.That(fixedSource).Contains(expected);
            await Check.That(fixedSource).Contains("public static async Task Scenario()");
            await Check.That(fixedSource).Contains("using static Catchy.StatelessAlias;").And().Contains("using Catchy;");
            await Check.That(CompileErrors(fixedSource)).IsEmpty();
        }

        [Test]
        [Arguments("order.Should().BeEquivalentTo(new Order(), o => o);")]
        [Arguments("count.Should().Be(2, \"of {0}\", 2);")]
        [Arguments("count.Should().Be(2, \"a\").And.BeGreaterThan(1, \"b\");")]
        [Arguments("name.Should().Contain(\"d\", OccurrenceConstraint.Once);")]
        [Arguments("act.Should().Throw<InvalidOperationException>().WithMessage(\"x\");")]
        [Arguments("order.Should().NotBeNull().And.Be(order.Should());")]
        [Arguments("name.ShouldContain(\"d\", Case.Sensitive);")]
        [Arguments("items.ShouldBe(new[] { 2, 1 }, ignoreOrder: true);")]
        [Arguments("System.Func<int> f = () => { count.Should().Be(2); return 1; };")]
        public async Task A_statement_without_a_counterpart_is_not_reported(string statement)
        {
            var diagnostics = await AnalyzeAsync(InTest(statement));

            await Check.That(diagnostics).IsEmpty();
        }

        [Test]
        public async Task The_entry_in_scope_is_used_and_no_using_is_added()
        {
            var usings = Header + "using Catchy;\nusing static Catchy.Stateless;\n";
            var source = InTest("count.Should().Be(2);", usings);

            var fixedSource = await FixAsync(source, source.IndexOf("count.Should", StringComparison.Ordinal));

            await Check.That(fixedSource).Contains("await Assert.That(count).Is(2);");
            await Check.That(fixedSource).DoesNotContain("StatelessAlias");
        }

        [Test]
        public async Task An_async_method_stays_as_it_is()
        {
            var source = InTest("await Task.Yield();\n        count.ShouldBe(2);");

            var fixedSource = await FixAsync(source, source.IndexOf("count.ShouldBe", StringComparison.Ordinal));

            await Check.That(fixedSource).Contains("public static async Task Scenario()").And().Contains("await Check.That(count).Is(2);");
        }

        [Test]
        public async Task Fix_all_turns_a_method_async_once_and_puts_back_what_does_not_compile()
        {
            // Catchy's collection assertions take an IEnumerable<T>: HasCountOf does not bind for an ArrayList.
            var source = InTest("count.Should().Be(2);\n        name.ShouldBe(\"Ada\");\n        legacy.Should().HaveCount(2);");

            var fixedSource = await FixAllAsync(source);

            await Check.That(fixedSource).Contains("public static async Task Scenario()")
                .And().Contains("await Check.That(count).Is(2);")
                .And().Contains("await Check.That(name).Is(\"Ada\");")
                .And().Contains("        legacy.Should().HaveCount(2);");
            await Check.That(CompileErrors(fixedSource)).IsEmpty();
        }

        [Test]
        public async Task No_fix_when_nothing_would_compile()
        {
            var source = InTest("legacy.Should().HaveCount(2);");

            await Check.That(await FixAsync(source, source.IndexOf("legacy.Should", StringComparison.Ordinal))).IsNull();
        }

        // ---- helpers ----

        private static readonly ImmutableArray<MetadataReference> References =
        [
            .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                .Select(p => MetadataReference.CreateFromFile(p)),
            MetadataReference.CreateFromFile(typeof(Asserter).Assembly.Location),
        ];

        private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

        private static readonly CSharpCompilationOptions CompilationOptions =
            new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable);

        private static CSharpCompilation Compile(string source)
            => CSharpCompilation.Create("Probe", [CSharpSyntaxTree.ParseText(source, ParseOptions)], References, CompilationOptions);

        private static List<Diagnostic> CompileErrors(string? source)
            => [.. Compile(source!).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error)];

        private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source)
        {
            var errors = CompileErrors(source);
            if (errors.Count > 0) throw new InvalidOperationException("Probe does not compile:\n" + string.Join("\n", errors));

            return await Compile(source).WithAnalyzers([new MigrationAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        }

        private static Document CreateDocument(AdhocWorkspace workspace, string source)
        {
            var project = workspace.AddProject(ProjectInfo.Create(ProjectId.CreateNewId(), VersionStamp.Default, "Probe", "Probe",
                LanguageNames.CSharp, compilationOptions: CompilationOptions, parseOptions: ParseOptions, metadataReferences: References));
            return workspace.AddDocument(project.Id, "Probe.cs", SourceText.From(source));
        }

        // Applies the fix for the diagnostic reported at or after `at`; null when none is offered.
        private static async Task<string?> FixAsync(string source, int at)
        {
            using var workspace = new AdhocWorkspace();
            var document = CreateDocument(workspace, source);

            var diagnostic = (await AnalyzeAsync(source)).OrderBy(d => d.Location.SourceSpan.Start)
                .First(d => d.Location.SourceSpan.End >= at);
            var actions = new List<CodeAction>();
            var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None);
            await new MigrationCodeFix().RegisterCodeFixesAsync(context);

            if (actions.Count == 0) return null;
            return await ApplyAsync(actions.Single(), document);
        }

        private static async Task<string?> FixAllAsync(string source)
        {
            using var workspace = new AdhocWorkspace();
            var document = CreateDocument(workspace, source);
            var diagnostics = await AnalyzeAsync(source);
            var fix = new MigrationCodeFix();

            var context = new FixAllContext(document, fix, FixAllScope.Document, "Rewrite in Catchy", [MigrationAnalyzer.DiagnosticId],
                new DiagnosticProvider(diagnostics), CancellationToken.None);
            var action = await fix.GetFixAllProvider().GetFixAsync(context);
            return action is null ? null : await ApplyAsync(action, document);
        }

        private static async Task<string> ApplyAsync(CodeAction action, Document document)
        {
            var operations = await action.GetOperationsAsync(CancellationToken.None);
            var changed = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution.GetDocument(document.Id)!;
            return (await changed.GetTextAsync()).ToString();
        }

        private sealed class DiagnosticProvider(ImmutableArray<Diagnostic> diagnostics) : FixAllContext.DiagnosticProvider
        {
            public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
                => Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);

            public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken)
                => Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);

            public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken)
                => Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);
        }
    }
}
