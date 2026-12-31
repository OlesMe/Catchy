using Catchy;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyCoreTests.Assertions.Snapshots
{
    /// <summary>MatchesSnapshot and MatchesInlineSnapshot: the value as text against a stored or written-in expected text.</summary>
    public sealed class SnapshotAssertionsTests : IDisposable
    {
        public enum OrderStatus { Open, Shipped }

        public sealed record Line(string Sku, int Qty);

        public sealed record Order(Guid Id, DateTime Placed, OrderStatus Status, IReadOnlyList<Line> Lines, string? Note);

        public sealed class Node
        {
            public string Name { get; init; } = "";
            public Node? Parent { get; set; }
            public int Broken => throw new InvalidOperationException("not loaded");
        }

        private readonly string _dir = Directory.CreateTempSubdirectory("catchy-snapshots-").FullName;

        public void Dispose() => Directory.Delete(_dir, recursive: true);

        private StatefulAsserter In(bool accept = false, Action<SnapshotSettings>? configure = null, string? dir = null)
            => Asserter.NewStateful(s =>
            {
                s.Snapshots.Directory = dir ?? _dir;
                s.Snapshots.Accept = accept;
                configure?.Invoke(s.Snapshots);
            });

        private string FileOf(string member, string extension, string kind = "verified")
            => Path.Combine(_dir, $"{nameof(SnapshotAssertionsTests)}.{member}.{kind}.{extension}");

        private static readonly Guid Id = Guid.Parse("5b1c2a3e-0000-4000-8000-000000000001");

        private static Order SampleOrder(string note = "leave at the door") => new(Id, new DateTime(2026, 12, 27, 10, 0, 0, DateTimeKind.Utc),
            OrderStatus.Open, [new Line("A-1", 2), new Line("B-7", 1)], note);

        [Fact]
        public async Task A_missing_snapshot_fails_and_writes_the_received_file()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await In().That(SampleOrder()).MatchesSnapshot());

            var received = FileOf(nameof(A_missing_snapshot_fails_and_writes_the_received_file), "json", "received");
            AssertionFailureAsserts.ContainsAll(message, "there is none yet", received, "rename it to", "CATCHY_ACCEPT_SNAPSHOTS=1");
            await Check.That(File.Exists(received)).IsTrue();
        }

        [Fact]
        public async Task An_object_is_written_as_json_of_its_members_with_ids_and_dates_scrubbed()
        {
            await In(accept: true).That(SampleOrder()).MatchesSnapshot();

            var text = await File.ReadAllTextAsync(FileOf(nameof(An_object_is_written_as_json_of_its_members_with_ids_and_dates_scrubbed), "json"));
            await Check.That(text).Is("""
                {
                  "Id": "Guid_1",
                  "Placed": "DateTime_1",
                  "Status": "Open",
                  "Lines": [
                    {
                      "Sku": "A-1",
                      "Qty": 2
                    },
                    {
                      "Sku": "B-7",
                      "Qty": 1
                    }
                  ],
                  "Note": "leave at the door"
                }

                """.Replace("\r\n", "\n"));
        }

        [Fact]
        public async Task An_accepted_snapshot_then_matches_and_a_change_shows_a_line_diff()
        {
            await In(accept: true).That(SampleOrder()).MatchesSnapshot();
            await In().That(SampleOrder()).MatchesSnapshot();

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await In().That(SampleOrder("ring twice")).MatchesSnapshot("changed"));
            await Check.That(message).Contains("there is none yet");

            File.Move(FileOf(nameof(An_accepted_snapshot_then_matches_and_a_change_shows_a_line_diff) + ".changed", "json", "received"),
                FileOf(nameof(An_accepted_snapshot_then_matches_and_a_change_shows_a_line_diff) + ".changed", "json"));
            await In().That(SampleOrder("ring twice")).MatchesSnapshot("changed");

            // A changed value, against a copy of the accepted snapshot: one snapshot takes one text per run.
            var copy = Directory.CreateDirectory(Path.Combine(_dir, "copy")).FullName;
            var name = Path.GetFileName(FileOf(nameof(An_accepted_snapshot_then_matches_and_a_change_shows_a_line_diff), "json"));
            File.Copy(Path.Combine(_dir, name), Path.Combine(copy, name));
            message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await In(dir: copy).That(SampleOrder() with { Status = OrderStatus.Shipped }).MatchesSnapshot());
            AssertionFailureAsserts.ContainsAll(message,
                "but it differs:",
                "@@ line 2",
                "-   \"Status\": \"Open\",",
                "+   \"Status\": \"Shipped\",",
                "    \"Lines\": [");
            await Check.That(File.Exists(Path.Combine(copy, name.Replace(".verified.", ".received.")))).IsTrue();
        }

        [Fact]
        public async Task A_match_removes_a_stale_received_file()
        {
            var member = nameof(A_match_removes_a_stale_received_file);
            await In(accept: true).That("text").MatchesSnapshot();
            await File.WriteAllTextAsync(FileOf(member, "txt", "received"), "old");

            await In().That("text").MatchesSnapshot();

            await Check.That(File.Exists(FileOf(member, "txt", "received"))).IsFalse();
        }

        [Fact]
        public async Task A_string_is_stored_as_it_is_in_a_txt_file()
        {
            await In(accept: true).That("line one\r\nline \"two\"").MatchesSnapshot();

            await Check.That(await File.ReadAllTextAsync(FileOf(nameof(A_string_is_stored_as_it_is_in_a_txt_file), "txt"))).Is("line one\nline \"two\"\n");
        }

        [Fact]
        public async Task The_same_guid_gets_the_same_number_and_scrubbing_can_be_turned_off()
        {
            var other = Guid.Parse("5b1c2a3e-0000-4000-8000-000000000002");
            await In(accept: true).That(new[] { Id, other, Id }).MatchesSnapshot("scrubbed");
            await In(accept: true, s => s.ScrubGuids = false).That(new[] { Id }).MatchesSnapshot("raw");

            var member = nameof(The_same_guid_gets_the_same_number_and_scrubbing_can_be_turned_off);
            await Check.That((await File.ReadAllTextAsync(FileOf(member + ".scrubbed", "json"))).Replace("\r\n", "\n"))
                .Is("[\n  \"Guid_1\",\n  \"Guid_2\",\n  \"Guid_1\"\n]\n");
            await Check.That(await File.ReadAllTextAsync(FileOf(member + ".raw", "json"))).Contains(Id.ToString());
        }

        [Fact]
        public async Task Dictionaries_members_that_throw_and_cycles_are_written()
        {
            var root = new Node { Name = "root" };
            root.Parent = root;
            var value = new Dictionary<string, object?> { ["count"] = 3, ["ratio"] = double.NaN, ["node"] = root, ["none"] = null };

            await In(accept: true).That(value).MatchesSnapshot();

            var text = await File.ReadAllTextAsync(FileOf(nameof(Dictionaries_members_that_throw_and_cycles_are_written), "json"));
            AssertionFailureAsserts.ContainsAll(text,
                "\"count\": 3",
                "\"ratio\": \"NaN\"",
                "\"Parent\": \"cycle: Node\"",
                "\"Broken\": \"threw InvalidOperationException: not loaded\"",
                "\"none\": null");
        }

        [Fact]
        public async Task Scrubbers_replace_text_the_settings_do_not_cover()
        {
            await In(accept: true, s => s.Scrubbers.Add(t => t.Replace("door", "[place]"))).That(SampleOrder()).MatchesSnapshot();

            await Check.That(await File.ReadAllTextAsync(FileOf(nameof(Scrubbers_replace_text_the_settings_do_not_cover), "json")))
                .Contains("\"Note\": \"leave at the [place]\"");
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        public async Task Cases_of_one_test_need_a_name_each(int qty)
        {
            var first = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await In().That(new Line("A", 0)).MatchesSnapshot("cases"));
            var again = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await In().That(new Line("A", qty)).MatchesSnapshot("cases"));

            await Check.That(first).Contains("there is none yet");
            AssertionFailureAsserts.ContainsAll(again, "already matched in this run with other text", "MatchesSnapshot(name)");
        }

        [Fact]
        public async Task By_default_the_snapshot_is_next_to_the_test_file()
            => await Check.That(new Line("A-1", 2)).MatchesSnapshot();

        [Fact]
        public async Task An_inline_snapshot_matches_the_literal()
            => await Check.That(new Line("A-1", 2)).MatchesInlineSnapshot("""
                {
                  "Sku": "A-1",
                  "Qty": 2
                }
                """);

        [Fact]
        public async Task An_inline_snapshot_that_differs_shows_the_diff_and_where_it_would_be_written()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That("one\ntwo").MatchesInlineSnapshot("one\nthree"));

            AssertionFailureAsserts.ContainsAll(message, "but it differs:", "- three", "+ two", "SnapshotAssertionsTests.cs:", "CATCHY_ACCEPT_SNAPSHOTS=1");
        }

        [Fact]
        public async Task A_missing_inline_snapshot_shows_the_received_text()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(new Line("A-1", 2)).MatchesInlineSnapshot());

            AssertionFailureAsserts.ContainsAll(message, "there is none yet. Received:", "\"Sku\": \"A-1\"");
        }

        [Fact]
        public async Task Accepting_writes_the_inline_snapshots_into_the_source()
        {
            var source = Path.Combine(_dir, "Sample.cs");
            await File.WriteAllTextAsync(source, string.Join("\r\n",
                "class T",
                "{",
                "    async Task A() => await Check.That(x).MatchesInlineSnapshot();",
                "    async Task B()",
                "    {",
                "        await Check.That(y)",
                "            .MatchesInlineSnapshot(\"old \\\" text\");",
                "    }",
                "}"));

            var accept = In(accept: true);
            await accept.That("first\nsecond").MatchesInlineSnapshot(null, source, 3);
            await accept.That("say \"\"\"hi\"\"\"").MatchesInlineSnapshot("old \" text", source, 7);

            await Check.That(await File.ReadAllTextAsync(source)).Is(string.Join("\r\n",
                "class T",
                "{",
                "    async Task A() => await Check.That(x).MatchesInlineSnapshot(\"\"\"",
                "        first",
                "        second",
                "        \"\"\");",
                "    async Task B()",
                "    {",
                "        await Check.That(y)",
                "            .MatchesInlineSnapshot(\"\"\"\"",
                "                say \"\"\"hi\"\"\"",
                "                \"\"\"\");",
                "    }",
                "}"));
        }
    }
}
