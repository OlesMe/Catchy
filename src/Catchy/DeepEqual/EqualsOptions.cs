namespace Catchy
{
    public sealed class EqualsOptions
    {
        /// <summary>
        /// Members of two different types pair up by name ignoring case (<c>Id</c> with <c>ID</c>); an exact name still
        /// comes first. String values compare by <see cref="StringComparison"/>.
        /// </summary>
        public bool IgnoreMemberNameCase { get; set; }
        public bool IgnoreNullProperties { get; set; }
        public bool IgnoreCyclicReferences { get; set; }
        public StringComparison StringComparison { get; set; } = StringComparison.Ordinal;
        public bool IgnoreCollectionOrder { get; set; }
        public bool IgnoreExtraProperties { get; set; }
        public List<string> ExcludedProperties { get; } = [];
        public double? FloatTolerance { get; set; }
        public Func<string, bool>? PropertyFilter { get; set; }

        /// <summary>Shallow copy — used by slot-mutation helpers to avoid in-place modification.</summary>
        internal EqualsOptions Clone()
        {
            var copy = new EqualsOptions
            {
                IgnoreMemberNameCase = IgnoreMemberNameCase,
                IgnoreNullProperties = IgnoreNullProperties,
                IgnoreCyclicReferences = IgnoreCyclicReferences,
                StringComparison = StringComparison,
                IgnoreCollectionOrder = IgnoreCollectionOrder,
                IgnoreExtraProperties = IgnoreExtraProperties,
                FloatTolerance = FloatTolerance,
                PropertyFilter = PropertyFilter,
            };
            copy.ExcludedProperties.AddRange(ExcludedProperties);
            return copy;
        }

        // The options that differ from the defaults, for a failure message: "collections in any order; excluding Id".
        internal string Describe()
        {
            var parts = new List<string>();
            if (IgnoreCollectionOrder) parts.Add("collections in any order");
            if (IgnoreMemberNameCase) parts.Add("member names ignoring case");
            if (StringComparison != StringComparison.Ordinal) parts.Add($"strings by {StringComparison}");
            if (FloatTolerance is { } tolerance) parts.Add($"floating-point within {Sdk.ValueFormatter.Format(tolerance)}");
            if (IgnoreExtraProperties) parts.Add("members missing on expected ignored");
            if (IgnoreNullProperties) parts.Add("members null on both sides skipped");
            if (IgnoreCyclicReferences) parts.Add("cycles allowed");
            if (ExcludedProperties.Count > 0) parts.Add($"excluding {string.Join(", ", ExcludedProperties)}");
            if (PropertyFilter is not null) parts.Add("excluding members by filter");
            return string.Join("; ", parts);
        }

        internal bool ShouldExclude(string propertyName) =>
            PropertyFilter?.Invoke(propertyName) == true
            || ExcludedProperties.Any(p =>
                string.Equals(p, propertyName, StringComparison.OrdinalIgnoreCase));
    }
}
