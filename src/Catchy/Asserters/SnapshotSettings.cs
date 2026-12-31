namespace Catchy
{
    /// <summary>
    /// How snapshots are written and stored: part of <see cref="AssertionSettings"/>, so set globally or per asserter
    /// (<c>Asserter.NewStateful(s =&gt; s.Snapshots.ScrubDates = false)</c>).
    /// </summary>
    public sealed class SnapshotSettings
    {
        /// <summary>The environment variable that turns on <see cref="Accept"/>: <c>1</c> or <c>true</c>.</summary>
        public const string AcceptVariable = "CATCHY_ACCEPT_SNAPSHOTS";

        /// <summary>
        /// The folder of the snapshot files. Null (the default): the folder of the test's source file, from the
        /// <c>[CallerFilePath]</c> the compiler recorded at the <c>That</c> call.
        /// </summary>
        public string? Directory { get; set; }

        /// <summary>Writes each <see cref="Guid"/> as <c>Guid_1</c>, <c>Guid_2</c>, ... in order of first appearance. On by default.</summary>
        public bool ScrubGuids { get; set; } = true;

        /// <summary>
        /// Writes each <see cref="DateTime"/> and <see cref="DateTimeOffset"/> as <c>DateTime_1</c>,
        /// <c>DateTimeOffset_1</c>, ... in order of first appearance. On by default.
        /// </summary>
        public bool ScrubDates { get; set; } = true;

        /// <summary>Replacements applied in order to the written text, for values the settings above do not cover.</summary>
        public List<Func<string, string>> Scrubbers { get; set; } = [];

        /// <summary>
        /// Writes the received text as the snapshot instead of comparing: the <c>.verified</c> file, or the literal of
        /// an inline snapshot in the test's source. Defaults to the <see cref="AcceptVariable"/> environment variable.
        /// </summary>
        public bool Accept { get; set; } = AcceptFromEnvironment();

        /// <summary>An independent copy.</summary>
        public SnapshotSettings Clone() => new()
        {
            Directory = Directory,
            ScrubGuids = ScrubGuids,
            ScrubDates = ScrubDates,
            Scrubbers = [.. Scrubbers],
            Accept = Accept,
        };

        private static bool AcceptFromEnvironment()
            => Environment.GetEnvironmentVariable(AcceptVariable) is { } value
            && (value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase));
    }
}
