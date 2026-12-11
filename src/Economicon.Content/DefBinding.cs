// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// One def's walk: the faults found, the positions collected, and the hand-off written as long as no
/// fault has been found. After the first fault nothing more is written - the hand-off is thrown away -
/// while the walk goes on, so the def's remaining fields are still checked.
/// </summary>
internal sealed partial class DefBinding(JsonSerializerOptions options, Utf8JsonWriter writer)
{
    // Room for the longest number a def file may hold: the 256 digits the grammar allows, a sign, a point
    // and a little over (NumberText; questions.md, A2). Anything longer is refused whatever it says, and an
    // ID is shorter than this again (NamespacedId.MaxLength), so one buffer serves both.
    private const int LongestNumberText = 288;

    private readonly List<ContentError> _faults = [];
    private readonly List<BoundField> _positions = [];

    // The pack:name every reference field named. The record itself holds the target's dense ID alone, and
    // no dense ID is known while a def file is still being read, so the names are kept here for the stage
    // that reports an unresolved one and for a printed def (progress.md, T7).
    private readonly List<BoundReference> _references = [];

    // A value's text as characters, for the two things that read one: a number's digits and a reference's
    // ID. One buffer for the whole load rather than a stack buffer per value, because a stack buffer is
    // cleared before it is used - 576 bytes a number, which a load of 200,000 numbers pays for twice over
    // in memory the processor has to write (progress.md, T10).
    private readonly char[] _text = new char[LongestNumberText];

    // One ID per distinct target over the whole load, found by the characters of the file's own bytes. A
    // pack holds tens of thousands of references and they name a few hundred defs between them, so an ID
    // per reference is tens of thousands of strings a load pays a collection for (progress.md, T7).
    private readonly Dictionary<string, NamespacedId> _targets = new(StringComparer.Ordinal);

    // The fields of one record type, read off the generated metadata, which never changes, so they are
    // worked out once for a load rather than once per def (progress.md, T9).
    private readonly Dictionary<JsonTypeInfo, DefField[]> _fieldsOf = [];

    private NamespacedId _typeId;
    private NamespacedId _id;

    // Which of a record type's fields were written, record by record: a record's own run starts where it was
    // entered, so judging a required field's presence costs integer comparisons rather than reading each
    // name off the file again (progress.md, T3's follow-up on the quadratic scan).
    private readonly List<int> _written = [];

    public bool IsClean { get; private set; } = true;

    /// <summary>
    /// Makes the walk ready for the next def. The lists are cleared and kept, so a load of 20,000 defs
    /// allocates one of each rather than 20,000; what a finished def took away - its positions and its
    /// faults - was copied out of them before this is called (<see cref="DefBinder"/>).
    /// </summary>
    public void StartOver(NamespacedId typeId, NamespacedId id)
    {
        _typeId = typeId;
        _id = id;
        _faults.Clear();
        _positions.Clear();
        _references.Clear();
        _written.Clear();
        IsClean = true;
    }

    public ImmutableArray<BoundField> Positions => [.. _positions];

    public ImmutableArray<BoundReference> References => [.. _references];

    /// <summary>
    /// What is wrong with the def, in the one order the whole load reports in: the line each fault is at, and
    /// then the field path, so a def is told about its own first line before the lines of its fields and two
    /// faults of one line always come out the same way round. Sorted here because the walk finds them in the
    /// order the fields were written, with the fields that were left out last.
    /// </summary>
    public List<ContentError> Faults()
    {
        _faults.Sort(static (left, right) =>
        {
            var line = left.Where.Line.CompareTo(right.Where.Line);
            return line != 0 ? line : string.CompareOrdinal(FieldPathOf(left), FieldPathOf(right));
        });

        return _faults;
    }

    public void Check(JsonTypeInfo record, WrittenFields written, FieldPath at)
    {
        if (IsClean)
        {
            writer.WriteStartObject();
        }

        var fields = FieldsOf(record);
        var mark = _written.Count;
        for (var field = 0; field < written.Count; field++)
        {
            CheckField(fields, written.At(field), at);
        }

        ReportMissing(fields, written, at, mark);
        _written.RemoveRange(mark, _written.Count - mark);
        if (IsClean)
        {
            writer.WriteEndObject();
        }
    }

    /// <summary>One field as a def or a nested record of it wrote it.</summary>
    private void CheckField(DefField[] fields, ContentValue member, FieldPath at)
    {
        var value = member.Child(0);

        // By the file's own bytes, so the name of a field costs no string: a pack of 20,000 defs writes
        // hundreds of thousands of them (progress.md, T9). A field of a def type can never be one of the
        // names below, because the registry refuses a def type that declares one, so a name that is found
        // here needs none of those checks.
        var found = IndexOfFieldNamed(fields, member.RawText);
        if (found < 0)
        {
            CheckUnknownField(member, value, at);
            return;
        }

        var field = fields[found];
        var fieldAt = at.Field(found, field.Name);
        _written.Add(found);
        _positions.Add(new BoundField(fieldAt.Text, value.Where));
        if (IsClean)
        {
            // The name as UTF-8, worked out with the table: the writer would otherwise encode the same
            // dozen names once for every def of the pack.
            writer.WritePropertyName(field.Written);
        }

        WriteValue(field.Holds, fieldAt, value);
    }

    // A name no field of the def type carries: one of the two the loader itself read, one kept for a feature
    // still to come, or a mistake. Off the walk's own path, because it is the one place a field's name has to
    // become a string and nothing in a pack that loads ever reaches it.
    private void CheckUnknownField(ContentValue member, ContentValue value, FieldPath at)
    {
        // Only on the def itself: inside a nested record these are fields like any other, so a
        // stray one is reported rather than quietly passed over. By the file's bytes, because every def
        // writes both of them and nothing else here is reached by a def that loads.
        if (at.Text.Length == 0 && IsTheLoaders(member.RawText))
        {
            return;
        }

        var name = member.Text;

        // Also only on the def itself: inheritance and patching read these off a def, so a def type may
        // declare none of them (DefTypeRegistry) and a pack that writes one is told now rather than
        // having its value quietly read as a field (questions.md, A5).
        if (at.Text.Length == 0 && ReservedFieldNames.Includes(name))
        {
            Fault(ContentErrorKind.ReservedFieldName, value.Where, name,
                $"'{name}' is one of the field names kept for features still to come " +
                $"({string.Join(", ", ReservedFieldNames.All)}), so a def may not have a field of its own under it");
            return;
        }

        // The def type as the file names it, not the name of the record it binds to: a modder has
        // read the one and never the other. The field path says which record of the def it is in.
        Fault(ContentErrorKind.UnknownField, value.Where, Join(at.Text, name),
            $"'{name}' is not a field of '{_typeId}'");
    }

    // A field that is there but wrong is never also reported missing: presence is the name being written,
    // whatever its value turned out to be.
    private void ReportMissing(DefField[] fields, WrittenFields written, FieldPath at, int mark)
    {
        for (var field = 0; field < fields.Length; field++)
        {
            if (fields[field].Required && !WasWritten(field, mark))
            {
                var path = at.Field(field, fields[field].Name).Text;
                Fault(ContentErrorKind.MissingField, written.Where, path,
                    $"a def of '{_typeId}' needs a field '{path}' and this one has none");
            }
        }
    }

    private bool WasWritten(int field, int mark)
    {
        for (var at = mark; at < _written.Count; at++)
        {
            if (_written[at] == field)
            {
                return true;
            }
        }

        return false;
    }

    private void Fault(ContentErrorKind kind, ContentLocation where, string fieldPath, string message)
    {
        IsClean = false;
        _faults.Add(new ContentError(kind, ContentStage.Binding, where, message)
        {
            Ids = [_typeId.ToString(), _id.ToString(), fieldPath],
        });
    }

    // The def type, the def's ID and then the field path: what every fault of a bound field is about.
    private static string FieldPathOf(ContentError fault) => fault.Ids[^1];

    // The loader has read these two off the def before it knows which def type this is, so they are not
    // the def type's to have and not unknown fields either (progress.md, T3: the def file layout).
    private static bool IsTheLoaders(ReadOnlySpan<byte> name)
        => name.SequenceEqual(ReservedFieldNames.TypeInBytes)
        || name.SequenceEqual(ReservedFieldNames.IdInBytes);

    // Where in the record type the field with these bytes is, or -1. A dozen span comparisons cost nothing
    // beside the string a name would otherwise become, and a mismatch is settled by the length or the first
    // byte (progress.md, T9).
    private static int IndexOfFieldNamed(DefField[] fields, ReadOnlySpan<byte> name)
    {
        for (var at = 0; at < fields.Length; at++)
        {
            if (name.SequenceEqual(fields[at].Utf8Name))
            {
                return at;
            }
        }

        return -1;
    }

    private DefField[] FieldsOf(JsonTypeInfo record)
    {
        if (!_fieldsOf.TryGetValue(record, out var fields))
        {
            fields = [.. record.Properties.Select(property => new DefField(property, options))];
            _fieldsOf[record] = fields;
        }

        return fields;
    }

    private static string Join(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

    /// <summary>
    /// One field of a def type, with its name in the two forms the walk needs it in: the file's bytes to
    /// match against, and the encoded form the hand-off is written with.
    /// </summary>
    internal sealed class DefField(JsonPropertyInfo field, JsonSerializerOptions options)
    {
        public string Name { get; } = field.Name;

        /// <summary>What the field holds, worked out once rather than per def (<see cref="DefValue"/>).</summary>
        public DefValue Holds { get; } = new(field.PropertyType, options);

        public bool Required { get; } = field.IsRequired;

        public byte[] Utf8Name { get; } = Encoding.UTF8.GetBytes(field.Name);

        public JsonEncodedText Written { get; } = JsonEncodedText.Encode(field.Name);
    }

    /// <summary>
    /// What one place of a def holds: its kind, what the items of a list hold, and the metadata a nested
    /// record binds through. Worked out when the walk first meets the record the place belongs to, because
    /// asking a C# type's kind per field is a dictionary lookup for every one of the hundreds of thousands
    /// of values a content load binds (progress.md, T10).
    /// </summary>
    internal sealed class DefValue
    {
        public DefValue(Type held, JsonSerializerOptions options)
        {
            var field = DefFieldType.Of(held, options);
            Kind = field.Kind;
            Item = field.Kind == DefFieldKind.List ? new DefValue(field.Element!, options) : null;
            Record = field.Kind is DefFieldKind.Record or DefFieldKind.Modifier or DefFieldKind.Effect
                ? options.GetTypeInfo(held)
                : null;
        }

        public DefFieldKind Kind { get; }

        /// <summary>What one item of this list holds, or null when this is not a list.</summary>
        public DefValue? Item { get; }

        /// <summary>The metadata of this nested record, or null when this is not a record.</summary>
        public JsonTypeInfo? Record { get; }
    }

    /// <summary>
    /// Where a field sits inside a def, as a fault and a bound field name it: <c>part.weight</c> for a field
    /// of a nested record, <c>steps[2]</c> for an item of a list. One node for each place, made the first
    /// time a def is walked through it and kept for every def after, so a load of 20,000 defs builds each of
    /// its paths once instead of once a def (progress.md, T10).
    /// </summary>
    internal sealed class FieldPath(string text)
    {
        private FieldPath?[] _fields = [];
        private FieldPath?[] _items = [];

        public string Text { get; } = text;

        /// <summary>The place of the field at <paramref name="at"/> of the record written here.</summary>
        public FieldPath Field(int at, string name)
        {
            Room(ref _fields, at);
            return _fields[at] ??= new FieldPath(Join(Text, name));
        }

        /// <summary>The place of one item of the list written here.</summary>
        public FieldPath Item(int at)
        {
            Room(ref _items, at);
            return _items[at] ??= new FieldPath(FormattableString.Invariant($"{Text}[{at}]"));
        }

        // Doubling, so the first def of a def type that holds a long list does not copy the places it has
        // made once per item.
        private static void Room(ref FieldPath?[] places, int at)
        {
            if (at < places.Length)
            {
                return;
            }

            Array.Resize(ref places, int.Max(at + 1, places.Length * 2));
        }
    }
}
