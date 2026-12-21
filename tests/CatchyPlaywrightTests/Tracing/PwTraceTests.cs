using System.IO.Compression;
using Catchy;
using Catchy.Sdk;
using CatchyPlaywrightTests.Support;
using static Catchy.StatelessAlias;

namespace CatchyPlaywrightTests.Tracing
{
    // The calls a check makes inside PwTrace's group are recorded in the trace under the check's title, at the given line.
    public sealed class PwTraceTests : PlaywrightTestFixture
    {
        [Test]
        public async Task Calls_inside_the_zone_carry_its_title_and_line()
        {
            var page = EnsurePage();
            var traceFile = Path.Combine(Path.GetTempPath(), $"catchy-trace-{Guid.NewGuid():N}.zip");
            await Context!.Tracing.StartAsync(new() { Snapshots = false });

            var source = new SourceLocation(@"C:\Tests\Checkout\OrderTests.cs", 42, "Order_is_shown");
            var result = await PwTrace.InZoneAsync(page, "Check.That(locator).IsVisible()", source,
                () => PwExpect.OnLocatorAsync(page.Locator("#todo-input"), "to.be.visible", new() { TimeoutMs = 2000 }));

            await Context.Tracing.StopAsync(new() { Path = traceFile });
            await Check.That(result.Passed).IsTrue();

            var trace = ReadTrace(traceFile, ".trace");
            File.Delete(traceFile);
            // The group's event: {"type":"before","title":...,"method":"tracingGroup","stack":[{"file":...,"line":...,"column":...}]}
            await Check.That(trace).Contains("\"title\":\"Check.That(locator).IsVisible()\"")
                .And().Contains("\"stack\":[{\"file\":\"C:\\\\Tests\\\\Checkout\\\\OrderTests.cs\",\"line\":42,\"column\":0}]");
        }

        [Test]
        public async Task An_outer_zone_stays()
        {
            var page = EnsurePage();
            var outer = new SourceLocation("Outer.cs", 1, "Outer");
            var inner = new SourceLocation("Inner.cs", 2, "Inner");
            var traceFile = Path.Combine(Path.GetTempPath(), $"catchy-trace-{Guid.NewGuid():N}.zip");
            await Context!.Tracing.StartAsync(new() { Snapshots = false });

            await PwTrace.InZoneAsync(page, "outer", outer, () =>
                PwTrace.InZoneAsync(page, "inner", inner, () =>
                    PwExpect.OnLocatorAsync(page.Locator("#todo-input"), "to.be.visible", new() { TimeoutMs = 2000 })));

            await Context.Tracing.StopAsync(new() { Path = traceFile });
            var trace = ReadTrace(traceFile, ".trace");
            File.Delete(traceFile);
            await Check.That(trace).Contains("\"title\":\"outer\"").And().DoesNotContain("\"title\":\"inner\"");
        }

        // A plain Catchy chain: its entry names it, so the Playwright calls of an Expect-based check and of a polled one
        // appear under the chain's text at the line of this test that wrote it.
        [Test]
        public async Task A_chain_is_named_in_the_trace_at_its_line()
        {
            var page = EnsurePage();
            var traceFile = Path.Combine(Path.GetTempPath(), $"catchy-trace-{Guid.NewGuid():N}.zip");
            await Context!.Tracing.StartAsync(new() { Snapshots = false });

            var visibleLine = Line(); await Check.That(page.Locator("#todo-input")).IsVisible();
            var uniqueLine = Line(); await Check.That(page.Locator("#todo-input")).IsUnique();

            await Context.Tracing.StopAsync(new() { Path = traceFile });
            var trace = ReadTrace(traceFile, ".trace");
            File.Delete(traceFile);

            await Check.That(trace).Contains("\"title\":\"Check.That(page.Locator(\\\"#todo-input\\\")).IsVisible()\"")
                .And().Contains("\"title\":\"Check.That(page.Locator(\\\"#todo-input\\\")).IsUnique()\"")
                .And().Contains(nameof(PwTraceTests) + ".cs\",\"line\":" + visibleLine + ",")
                .And().Contains(nameof(PwTraceTests) + ".cs\",\"line\":" + uniqueLine + ",");
        }

        private static int Line([System.Runtime.CompilerServices.CallerLineNumber] int line = 0) => line;

        // Calls are in *.trace; their stacks (file names, lines) in trace.stacks.
        private static string ReadTrace(string zip, string extension)
        {
            using var archive = ZipFile.OpenRead(zip);
            return string.Join("\n", archive.Entries
                .Where(e => e.Name.EndsWith(extension, StringComparison.Ordinal))
                .Select(e => { using var r = new StreamReader(e.Open()); return r.ReadToEnd(); }));
        }
    }
}
