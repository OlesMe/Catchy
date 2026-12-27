using System.IO.Compression;
using Catchy;
using CatchyPlaywrightTests.Support;
using static Catchy.StatelessAlias;

namespace CatchyPlaywrightTests.Tracing
{
    // The ready hooks of Catchy.Playwright: a screenshot per failed chain, and the failure marked in the trace.
    public sealed class PwHooksTests : PlaywrightTestFixture
    {
        private const float Short = 300;

        [Test]
        public async Task A_failed_chain_leaves_one_screenshot_hard_or_soft()
        {
            var page = EnsurePage();
            var dir = Path.Combine(Path.GetTempPath(), $"catchy-shots-{Guid.NewGuid():N}");
            var assert = Asserter.NewStateful(s => s.OnAssertion = [PwHooks.ScreenshotOnFailure(page, dir)]);

            await assert.That(page).HasTitle("Playwright Test Page");
            await Check.That(Directory.Exists(dir)).IsFalse();

            await Check.That(async () => await assert.That(page).WithTimeout(Short).HasTitle("Nope")).Throws<AssertionException>();
            await assert.Soft.That(page).WithTimeout(Short).HasTitle("Nope either");
            assert.Soft.SoftState.Clear();

            var shots = Directory.GetFiles(dir, "*.png");
            Directory.Delete(dir, recursive: true);
            await Check.That(shots.Length).Is(2);
            await Check.That(Path.GetFileName(shots[0])).StartsWith(nameof(A_failed_chain_leaves_one_screenshot_hard_or_soft) + "-");
        }

        [Test]
        public async Task A_failure_is_marked_in_the_trace_at_its_line()
        {
            var page = EnsurePage();
            var traceFile = Path.Combine(Path.GetTempPath(), $"catchy-trace-{Guid.NewGuid():N}.zip");
            await Context!.Tracing.StartAsync(new() { Snapshots = false });
            var assert = Asserter.NewStateful(s => s.OnAssertion = [PwHooks.FailureInTrace(Context)]);

            await assert.That(page).HasTitle("Playwright Test Page");
            var line = Line(); await Check.That(async () => await assert.That(page).WithTimeout(Short).HasTitle("Nope")).Throws<AssertionException>();

            await Context.Tracing.StopAsync(new() { Path = traceFile });
            var trace = ReadTrace(traceFile);
            File.Delete(traceFile);

            await Check.That(trace).Contains("\"title\":\"❌ assert.That(page).WithTimeout(Short).HasTitle(\\\"Nope\\\")\"")
                .And().Contains(nameof(PwHooksTests) + ".cs\",\"line\":" + line + ",")
                .And().Contains("\\\"Nope\\\"")
                .And().DoesNotContain("❌ assert.That(page).HasTitle");
        }

        private static int Line([System.Runtime.CompilerServices.CallerLineNumber] int line = 0) => line;

        private static string ReadTrace(string zip)
        {
            using var archive = ZipFile.OpenRead(zip);
            return string.Join("\n", archive.Entries
                .Where(e => e.Name.EndsWith(".trace", StringComparison.Ordinal))
                .Select(e => { using var r = new StreamReader(e.Open()); return r.ReadToEnd(); }));
        }
    }
}
