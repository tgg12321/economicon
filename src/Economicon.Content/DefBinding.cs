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
    // The place an item of a list is written at, as a path says it: made once for the first few dozen
    // indices, because every item of every list of every def names one and a pack of 20,000 defs holds
    // hundreds of thousands of them (progress.md, T9).
    private static readonly ImmutableArray<string> ItemIndices = Indices();

    // Room for the longest number a def file may hold: the 256 digits the grammar allows, a sign, a point
    // and a little over (NumberText; questions.md, A2). Anything longer is refused whatever it says.
    private const int LongestNumberText = 288;

    private readonly List<ContentError> _faults = [];
    private readonly List<BoundField> _positions = [];

    // What a C# type holds, and the fields of one record type by name: both read off the generated metadata,
    // which never changes, so they are worked out once for a load rather than once per def (progress.md, T9).
    private readonly Dictionary<Type, DefFieldType> _kinds = [];
    private readonly Dictionary<JsonTypeInfo, DefField[]> _fieldsOf = [];

    private NamespacedId _typeId;
    private NamespacedId _id;

    // The names written, record by record: a record's own run starts where it was entered, so judging a
    // required field's presence costs ordinal comparisons rather than reading each name off the file
    // again (progress.md, T3's follow-up on the quadratic scan).
    private readonly List<string> _written = [];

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
        _written.Clear();
        IsClean = true;
    }

    public ImmutableArray<BoundField> Positions => [.. _positions];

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

    public void Check(JsonTypeInfo defType, WrittenFields written, string path)
    {
        if (IsClean)
        {
            writer.WriteStartObject();
        }

        var mark = _written.Count;
        for (var at = 0; at < written.Count; at++)
        {
            CheckField(defType, written.At(at), path);
        }

        ReportMissing(defType, written, path, mark);
        _written.RemoveRange(mark, _written.Count - mark);
        if (IsClean)
        {
            writer.WriteEndObject();
        }
    }

    /// <summary>One field as a def or a nested record of it wrote it.</summary>
    private void CheckField(JsonTypeInfo defType, ContentValue member, string path)
    {
        var value = member.Child(0);

        // By the file's own bytes, so the name of a field costs no string: a pack of 20,000 defs writes
        // hundreds of thousands of them (progress.md, T9). A field of a def type can never be one of the
        // names below, because the registry refuses a def type that declares one, so a name that is found
        // here needs none of those checks.
        var field = FieldNamed(defType, member.RawText);
        if (field is null)
        {
            CheckUnknownField(member, value, path);
            return;
        }

        var fieldPath = Join(path, field.Name);
        _written.Add(field.Name);
        _positions.Add(new BoundField(fieldPath, value.Where));
        if (IsClean)
        {
            // The name as UTF-8, worked out with the table: the writer would otherwise encode the same
            // dozen names once for every def of the pack.
            writer.WritePropertyName(field.Written);
        }

        WriteField(field.Field.PropertyType, fieldPath, value);
    }

    // A name no field of the def type carries: one of the two the loader itself read, one kept for a feature
    // still to come, or a mistake. Off the walk's own path, because it is the one place a field's name has to
    // become a string and nothing in a pack that loads ever reaches it.
    private void CheckUnknownField(ContentValue member, ContentValue value, string path)
    {
        var name = member.Text;

        // Only on the def itself: inside a nested record these are fields like any other, so a
        // stray one is reported rather than quietly passed over.
        if (path.Length == 0 && IsTheLoaders(name))
        {
            return;
        }

        // Also only on the def itself: inheritance and patching read these off a def, so a def type may
        // declare none of them (DefTypeRegistry) and a pack that writes one is told now rather than
        // having its value quietly read as a field (questions.md, A5).
        if (path.Length == 0 && ReservedFieldNames.Includes(name))
        {
            Fault(ContentErrorKind.ReservedFieldName, value.Where, name,
                $"'{name}' is one of the field names kept for features still to come " +
                $"({string.Join(", ", ReservedFieldNames.All)}), so a def may not have a field of its own under it");
            return;
        }

        // The def type as the file names it, not the name of the record it binds to: a modder has
        // read the one and never the other. The field path says which record of the def it is in.
        Fault(ContentErrorKind.UnknownField, value.Where, Join(path, name),
            $"'{name}' is not a field of '{_typeId}'");
    }

    // A field that is there but wrong is never also reported missing: presence is the name being written,
    // whatever its value turned out to be.
    private void ReportMissing(JsonTypeInfo defType, WrittenFields written, string path, int mark)
    {
        foreach (var property in defType.Properties)
        {
            if (property.IsRequired && !WasWritten(property.Name, mark))
            {
                Fault(ContentErrorKind.MissingField, written.Where, Join(path, property.Name),
                    $"a def of '{_typeId}' needs a field '{Join(path, property.Name)}' and this one has none");
            }
        }
    }

    private bool WasWritten(string name, int mark)
    {
        for (var at = mark; at < _written.Count; at++)
        {
            if (string.Equals(_written[at], name, StringComparison.Ordinal))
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
    private static bool IsTheLoaders(string name)
        => string.Equals(name, ReservedFieldNames.Type, StringComparison.Ordinal)
        || string.Equals(name, ReservedFieldNames.Id, StringComparison.Ordinal);

    // The field of a record type whose name is these bytes, or none. The table is worked out the first time
    // that type is met: a dozen span comparisons cost nothing beside the string a name would otherwise
    // become, and a mismatch is settled by the first byte (progress.md, T9).
    private DefField? FieldNamed(JsonTypeInfo defType, ReadOnlySpan<byte> name)
    {
        if (!_fieldsOf.TryGetValue(defType, out var fields))
        {
            fields = [.. defType.Properties.Select(static property => new DefField(property))];
            _fieldsOf[defType] = fields;
        }

        foreach (var field in fields)
        {
            if (name.SequenceEqual(field.Utf8Name))
            {
                return field;
            }
        }

        return null;
    }

    // The first indices a list item is written at, as text. Past them the path is built as it was.
    private static ImmutableArray<string> Indices()
    {
        var indices = ImmutableArray.CreateBuilder<string>(64);
        for (var index = 0; index < 64; index++)
        {
            indices.Add(index.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        return indices.MoveToImmutable();
    }

    private static string Join(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

    // One field of a def type, with its name in the two forms the walk needs it in: the file's bytes to
    // match against, and the encoded form the hand-off is written with.
    private sealed class DefField(JsonPropertyInfo field)
    {
        public JsonPropertyInfo Field { get; } = field;

        public string Name { get; } = field.Name;

        public byte[] Utf8Name { get; } = Encoding.UTF8.GetBytes(field.Name);

        public JsonEncodedText Written { get; } = JsonEncodedText.Encode(field.Name);
    }
}
