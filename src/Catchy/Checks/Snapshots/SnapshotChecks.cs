using System.Collections.Concurrent;

namespace Catchy.Sdk
{
    /// <summary>The checks behind <c>MatchesSnapshot</c> and <c>MatchesInlineSnapshot</c>.</summary>
    public static class SnapshotChecks
    {
        // The text each snapshot was matched or accepted with in this run, to catch one snapshot written by several cases.
        private static readonly ConcurrentDictionary<string, string> _seen = new(StringComparer.OrdinalIgnoreCase);

        private static string AcceptHint => $"run the tests with {SnapshotSettings.AcceptVariable}=1";

        /// <summary>
        /// The value matches the snapshot file next to the test: <c>&lt;file&gt;.&lt;member&gt;[.&lt;name&gt;].verified.json</c>
        /// (<c>.txt</c> for a string). The settings are read when the check runs.
        /// </summary>
        public static CheckOperation MatchesFile(Func<object?> value, AssertionPipeline pipeline, string? name, bool isSkipped)
        {
            string? failure = null;
            return CheckOperation.Sync(
                () =>
                {
                    failure = CompareFile(value(), pipeline.Settings.Snapshots, pipeline.Source, name);
                    return failure is null;
                },
                () => failure!,
                isSkipped);
        }

        /// <summary>The value matches <paramref name="expected"/>, the literal at <paramref name="file"/>:<paramref name="line"/>.</summary>
        public static CheckOperation MatchesInline(Func<object?> value, AssertionPipeline pipeline, string? expected,
            string file, int line, bool isSkipped)
        {
            string? failure = null;
            return CheckOperation.Sync(
                () =>
                {
                    failure = CompareInline(value(), pipeline.Settings.Snapshots, expected, file, line);
                    return failure is null;
                },
                () => failure!,
                isSkipped);
        }

        private static string? CompareFile(object? value, SnapshotSettings settings, SourceLocation source, string? name)
        {
            var (verified, received) = Paths(value, settings, source, name);
            var verifiedName = Path.GetFileName(verified);
            var text = SnapshotText.Of(value, settings);

            if (Repeated(verified, text))
                return $"Expected value to match the snapshot {verifiedName}, but it was already matched in this run with other "
                    + "text, by another case of the same test: give each case its own name, MatchesSnapshot(name)";

            if (settings.Accept)
            {
                File.WriteAllText(verified, text + "\n");
                File.Delete(received);
                return null;
            }
            if (!File.Exists(verified))
            {
                File.WriteAllText(received, text + "\n");
                return $"Expected value to match the snapshot {verifiedName}, but there is none yet"
                    + $"\n  received: {received}"
                    + $"\n  To accept it, review it and rename it to {verifiedName}, or {AcceptHint}.";
            }

            var expected = FileText(verified);
            if (expected == text)
            {
                File.Delete(received);
                return null;
            }
            File.WriteAllText(received, text + "\n");
            return $"Expected value to match the snapshot {verifiedName}, but it differs:{LineDiff.Build(expected, text)}"
                + $"\n  received: {received}"
                + $"\n  To accept it, rename it to {verifiedName}, or {AcceptHint}.";
        }

        private static string? CompareInline(object? value, SnapshotSettings settings, string? expected, string file, int line)
        {
            var text = SnapshotText.Of(value, settings);
            if (expected is not null && SnapshotText.Lines(expected) == text) return null;

            if (Repeated($"{file}:{line}", text))
                return "Expected value to match its inline snapshot, but it was already matched in this run with other text, "
                    + "by another case of the same test: use MatchesSnapshot(name) with a name per case";

            if (settings.Accept)
            {
                InlineSnapshotWriter.Write(file, line, text);
                return null;
            }
            var where = $"{Path.GetFileName(file)}:{line}";
            return expected is null
                ? $"Expected value to match its inline snapshot, but there is none yet. Received:{Indented(text)}"
                    + $"\n  To write it into {where}, {AcceptHint}."
                : $"Expected value to match its inline snapshot, but it differs:{LineDiff.Build(SnapshotText.Lines(expected), text)}"
                    + $"\n  To write the received text into {where}, {AcceptHint}.";
        }

        private static bool Repeated(string key, string text)
            => _seen.GetOrAdd(key, text) != text;

        private static (string Verified, string Received) Paths(object? value, SnapshotSettings settings, SourceLocation source, string? name)
        {
            var file = source.File;
            if (string.IsNullOrEmpty(file))
                throw new InvalidOperationException("A snapshot is named after the test's source file, and this chain has none: "
                    + "start it with That, which records the caller's file.");
            var directory = settings.Directory ?? Path.GetDirectoryName(file)!;
            if (!Directory.Exists(directory))
                throw new InvalidOperationException($"The snapshot folder {directory} does not exist. By default it is the folder of "
                    + "the test's source file as the compiler saw it ([CallerFilePath]); where the tests run elsewhere, set "
                    + "AssertionSettings.Global.Snapshots.Directory.");

            var stem = Path.GetFileNameWithoutExtension(file) + "." + source.Member + (name is null ? "" : "." + Safe(name));
            var extension = SnapshotText.IsPlainText(value) ? "txt" : "json";
            return (Path.Combine(directory, $"{stem}.verified.{extension}"), Path.Combine(directory, $"{stem}.received.{extension}"));
        }

        private static string Safe(string name)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name;
        }

        // The file's text without the one final line break the file is written with.
        private static string FileText(string path)
        {
            var text = SnapshotText.Lines(File.ReadAllText(path));
            return text.EndsWith("\n", StringComparison.Ordinal) ? text.Substring(0, text.Length - 1) : text;
        }

        private static string Indented(string text) => "\n    " + text.Replace("\n", "\n    ");
    }
}
