using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Catchy.Sdk
{
    /// <summary>
    /// The text of a snapshot: a string as it is, any other value as indented JSON written from its
    /// <see cref="TypeShape"/> (members in declaration order), so no serializer and no reflection under NativeAOT.
    /// </summary>
    internal sealed class SnapshotText
    {
        private readonly SnapshotSettings _settings;
        private readonly Dictionary<Guid, int> _guids = [];
        private readonly Dictionary<DateTime, int> _dateTimes = [];
        private readonly Dictionary<DateTimeOffset, int> _dateTimeOffsets = [];
        private readonly HashSet<object> _open = new(ByReference.Instance);

        private SnapshotText(SnapshotSettings settings) => _settings = settings;

        /// <summary>Whether <paramref name="value"/> is written as it is (a string) rather than as JSON.</summary>
        public static bool IsPlainText(object? value) => value is string;

        /// <summary>The scrubbed text of <paramref name="value"/>, with <c>\n</c> line endings.</summary>
        public static string Of(object? value, SnapshotSettings settings)
        {
            string text;
            if (value is string s)
                text = s;
            else
            {
                using var stream = new MemoryStream();
                using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
                {
                    Indented = true,
                    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                }))
                {
                    new SnapshotText(settings).Write(writer, value);
                }
                text = Encoding.UTF8.GetString(stream.ToArray());
            }
            foreach (var scrub in settings.Scrubbers) text = scrub(text);
            return Lines(text);
        }

        /// <summary>The text with <c>\n</c> line endings.</summary>
        public static string Lines(string text) => text.Replace("\r\n", "\n");

        private void Write(Utf8JsonWriter w, object? value)
        {
            switch (value)
            {
                case null: w.WriteNullValue(); return;
                case string s: w.WriteStringValue(s); return;
                case bool b: w.WriteBooleanValue(b); return;
                case char c: w.WriteStringValue(c.ToString()); return;
                case Enum e: w.WriteStringValue(e.ToString()); return;
                case byte[] bytes: w.WriteBase64StringValue(bytes); return;
                case Guid g: w.WriteStringValue(_settings.ScrubGuids ? Numbered(_guids, g, "Guid") : g.ToString()); return;
                case DateTime d:
                    w.WriteStringValue(_settings.ScrubDates ? Numbered(_dateTimes, d, "DateTime") : d.ToString("O", CultureInfo.InvariantCulture));
                    return;
                case DateTimeOffset d:
                    w.WriteStringValue(_settings.ScrubDates ? Numbered(_dateTimeOffsets, d, "DateTimeOffset") : d.ToString("O", CultureInfo.InvariantCulture));
                    return;
                case Exception e: w.WriteStringValue($"{e.GetType().Name}: {e.Message}"); return;
            }
            if (Number(w, value)) return;

            var type = value.GetType();
            if (value is not IEnumerable && DeepEqualEngine.IsComparedWhole(type))
            {
                w.WriteStringValue(value is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : value.ToString());
                return;
            }

            if (!type.IsValueType && !_open.Add(value))
            {
                w.WriteStringValue("cycle: " + TypeHelper.FriendlyName(type));
                return;
            }
            try
            {
                if (value is IDictionary dictionary) Dictionary(w, dictionary);
                else if (value is IEnumerable items) Array(w, items);
                else Members(w, value, type);
            }
            finally
            {
                if (!type.IsValueType) _open.Remove(value);
            }
        }

        private void Dictionary(Utf8JsonWriter w, IDictionary dictionary)
        {
            w.WriteStartObject();
            foreach (DictionaryEntry entry in dictionary)
            {
                w.WritePropertyName(Key(entry.Key));
                Write(w, entry.Value);
            }
            w.WriteEndObject();
        }

        private void Array(Utf8JsonWriter w, IEnumerable items)
        {
            w.WriteStartArray();
            foreach (var item in items) Write(w, item);
            w.WriteEndArray();
        }

        private void Members(Utf8JsonWriter w, object value, Type type)
        {
            var shape = TypeShapes.Get(type) ?? throw new NotSupportedException(
                $"A snapshot writes {TypeHelper.FriendlyName(type)} member by member, and under NativeAOT its members come from "
                + "the source generator, which sees the static type of the value passed to That. For a type known only at "
                + $"run time (a subtype, an implementation of an interface), add [assembly: ComparedByMembers(typeof({TypeHelper.FriendlyName(type)}))].");
            w.WriteStartObject();
            foreach (var member in shape.Members)
            {
                w.WritePropertyName(member.Name);
                object? memberValue;
                try
                {
                    memberValue = member.Get(value);
                }
                catch (Exception e)
                {
                    // The member's exception is part of what the value shows, as a debugger would show it.
                    w.WriteStringValue($"threw {e.GetType().Name}: {e.Message}");
                    continue;
                }
                Write(w, memberValue);
            }
            w.WriteEndObject();
        }

        private string Key(object key) => key switch
        {
            string s => s,
            Guid g when _settings.ScrubGuids => Numbered(_guids, g, "Guid"),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => key.ToString() ?? "",
        };

        private static bool Number(Utf8JsonWriter w, object value)
        {
            switch (value)
            {
                case int v: w.WriteNumberValue(v); return true;
                case long v: w.WriteNumberValue(v); return true;
                case short v: w.WriteNumberValue(v); return true;
                case sbyte v: w.WriteNumberValue(v); return true;
                case byte v: w.WriteNumberValue(v); return true;
                case uint v: w.WriteNumberValue(v); return true;
                case ulong v: w.WriteNumberValue(v); return true;
                case ushort v: w.WriteNumberValue(v); return true;
                case decimal v: w.WriteNumberValue(v); return true;
                case double v when IsFinite(v): w.WriteNumberValue(v); return true;
                case float v when IsFinite(v): w.WriteNumberValue(v); return true;
                case double v: w.WriteStringValue(v.ToString(CultureInfo.InvariantCulture)); return true;
                case float v: w.WriteStringValue(v.ToString(CultureInfo.InvariantCulture)); return true;
                default: return false;
            }
        }

        private static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        private static string Numbered<T>(Dictionary<T, int> seen, T value, string prefix) where T : notnull
        {
            if (!seen.TryGetValue(value, out var number))
            {
                number = seen.Count + 1;
                seen[value] = number;
            }
            return prefix + "_" + number.ToString(CultureInfo.InvariantCulture);
        }

        private sealed class ByReference : IEqualityComparer<object>
        {
            public static readonly ByReference Instance = new();

            public new bool Equals(object? x, object? y) => ReferenceEquals(x, y);

            public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
        }
    }
}
