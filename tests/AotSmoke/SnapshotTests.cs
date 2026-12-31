using Catchy;
using static Catchy.StatelessAlias;

namespace AotSmoke
{
    /// <summary>Snapshots under NativeAOT: values written from generated type shapes.</summary>
    public class SnapshotTests
    {
        public sealed record Line(string Sku, int Qty);

        public sealed record Order(Guid Id, IReadOnlyList<Line> Lines, Dictionary<string, int> Stock);

        private static Order Sample() => new(Guid.NewGuid(), [new Line("A-1", 2)], new() { ["A-1"] = 5 });

        [Test]
        public async Task An_inline_snapshot_of_a_record()
            => await Check.That(Sample()).MatchesInlineSnapshot("""
                {
                  "Id": "Guid_1",
                  "Lines": [
                    {
                      "Sku": "A-1",
                      "Qty": 2
                    }
                  ],
                  "Stock": {
                    "A-1": 5
                  }
                }
                """);

        [Test]
        public async Task A_snapshot_file_is_written_and_matched()
        {
            var dir = Directory.CreateTempSubdirectory("catchy-aot-snapshots-").FullName;
            try
            {
                await Asserter.NewStateful(s => { s.Snapshots.Directory = dir; s.Snapshots.Accept = true; })
                    .That(new[] { new Line("A-1", 2) }).MatchesSnapshot();
                await Asserter.NewStateful(s => s.Snapshots.Directory = dir)
                    .That(new[] { new Line("A-1", 2) }).MatchesSnapshot();
            }
            finally
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }
}
