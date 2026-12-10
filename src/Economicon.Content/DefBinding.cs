// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// One def's walk: the faults found, the positions collected, and the hand-off written as long as no
/// fault has been found. After the first fault nothing more is written - the hand-off is thrown away -
/// while the walk goes on, so the def's remaining fields are still checked.
/// </summary>
internal sealed class DefBinding(
    JsonSerializerOptions options,
    Utf8JsonWriter writer,
    NamespacedId typeId,
    NamespacedId id)
{
    private readonly List<ContentError> _faults = [];
    private readonly List<BoundField> _positions = [];

    // The names written, record by record: a record's own run starts where it was entered, so judging a
    // required field's presence costs ordinal comparisons rather than reading each name off the file
    // again (progress.md, T3's follow-up on the quadratic scan).
    private readonly List<string> _written = [];

    public bool IsClean { get; private set; } = true;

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
        var name = member.Text;
        var value = member.Child(0);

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

        var property = PropertyNamed(defType, name);
        if (property is null)
        {
            // The def type as the file names it, not the name of the record it binds to: a modder has
            // read the one and never the other. The field path says which record of the def it is in.
            Fault(ContentErrorKind.UnknownField, value.Where, Join(path, name),
                $"'{name}' is not a field of '{typeId}'");
            return;
        }

        _written.Add(property.Name);
        _positions.Add(new BoundField(Join(path, name), value.Where));
        if (IsClean)
        {
            writer.WritePropertyName(property.Name);
        }

        WriteField(property.PropertyType, Join(path, name), value);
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
                    $"a def of '{typeId}' needs a field '{Join(path, property.Name)}' and this one has none");
            }
        }
    }

    // Every kind the registry accepts, and it accepts nothing else, so there is no other case to meet.
    private void WriteField(Type fieldType, string path, ContentValue value)
    {
        var field = DefFieldType.Of(fieldType, options);
        switch (field.Kind)
        {
            case DefFieldKind.Whole:
                WriteWhole(path, value);
                break;

            case DefFieldKind.Step:
                WriteStep(path, value);
                break;

            case DefFieldKind.Truth:
                WriteTruth(path, value);
                break;

            case DefFieldKind.Text:
                WriteText(path, value);
                break;

            case DefFieldKind.Reference:
                WriteReference(path, value);
                break;

            case DefFieldKind.List:
                WriteList(field.Element!, path, value);
                break;

            default:
                WriteRecord(options.GetTypeInfo(fieldType), path, value);
                break;
        }
    }

    private void WriteRecord(JsonTypeInfo record, string path, ContentValue value)
    {
        if (value.Kind != ContentValueKind.Record)
        {
            Fault(ContentErrorKind.WrongFieldType, value.Where, path,
                $"a record was wanted, {Written(value.Kind)} is here");
            return;
        }

        Check(record, new WrittenFields(value), path);
    }

    private void WriteList(Type itemType, string path, ContentValue value)
    {
        if (value.Kind != ContentValueKind.Array)
        {
            Fault(ContentErrorKind.WrongFieldType, value.Where, path,
                $"a list was wanted, {Written(value.Kind)} is here");
            return;
        }

        if (value.ChildCount > DefSet.MaxListLength)
        {
            Fault(ContentErrorKind.ListTooLong, value.Where, path,
                FormattableString.Invariant(
                    $"a list holds at most {DefSet.MaxListLength} items; this one holds {value.ChildCount}"));
            return;
        }

        if (IsClean)
        {
            writer.WriteStartArray();
        }

        for (var index = 0; index < value.ChildCount; index++)
        {
            var item = value.Child(index);
            var itemPath = FormattableString.Invariant($"{path}[{index}]");
            _positions.Add(new BoundField(itemPath, item.Where));
            WriteField(itemType, itemPath, item);
        }

        if (IsClean)
        {
            writer.WriteEndArray();
        }
    }

    private void WriteWhole(string path, ContentValue value)
    {
        if (!IsNumber(path, value))
        {
            return;
        }

        if (!NumberText.TryParseWhole(value.Text, out var whole, out var reason))
        {
            Fault(ContentErrorKind.MalformedNumber, value.Where, path,
                $"'{value.Text}' is not a count: {NumberText.SaidPlainly(reason)}");
            return;
        }

        if (IsClean)
        {
            writer.WriteNumberValue(whole);
        }
    }

    private void WriteStep(string path, ContentValue value)
    {
        if (!IsNumber(path, value))
        {
            return;
        }

        if (!NumberText.TryParseFixed64(value.Text, out var step, out var reason))
        {
            Fault(ContentErrorKind.MalformedNumber, value.Where, path,
                $"'{value.Text}' is not a number here: {NumberText.SaidPlainly(reason)}");
            return;
        }

        // The raw step, so the converter on the other side reads one integer and no text twice.
        if (IsClean)
        {
            writer.WriteNumberValue(step.Raw);
        }
    }

    private void WriteTruth(string path, ContentValue value)
    {
        if (value.Kind is not (ContentValueKind.True or ContentValueKind.False))
        {
            Fault(ContentErrorKind.WrongFieldType, value.Where, path,
                $"true or false was wanted, {Written(value.Kind)} is here");
            return;
        }

        if (IsClean)
        {
            writer.WriteBooleanValue(value.Kind == ContentValueKind.True);
        }
    }

    private void WriteText(string path, ContentValue value)
    {
        if (value.Kind != ContentValueKind.Text)
        {
            Fault(ContentErrorKind.WrongFieldType, value.Where, path,
                $"text was wanted, {Written(value.Kind)} is here");
            return;
        }

        var written = value.QuotedText;
        var bytes = written.Length - 2;
        if (bytes > DefSet.MaxTextBytes)
        {
            Fault(ContentErrorKind.TextTooLong, value.Where, path,
                FormattableString.Invariant(
                    $"a text value holds at most {DefSet.MaxTextBytes} bytes; this one holds {bytes}"));
            return;
        }

        // The text exactly as the file wrote it, quotes and escapes included: the escapes are the
        // platform's to resolve when the hand-off is read, so no text is escaped or unescaped twice and
        // a value with no escape in it is copied straight across.
        if (IsClean)
        {
            writer.WriteRawValue(written);
        }
    }

    private void WriteReference(string path, ContentValue value)
    {
        if (value.Kind != ContentValueKind.Text)
        {
            Fault(ContentErrorKind.WrongFieldType, value.Where, path,
                $"a reference of the form 'pack:name' was wanted, {Written(value.Kind)} is here");
            return;
        }

        var written = value.Text;
        var reason = NamespacedId.ReasonItIsNotAnId(written);
        if (reason is not null)
        {
            Fault(ContentErrorKind.WrongFieldType, value.Where, path,
                $"'{written}' is not a reference of the form 'pack:name': {reason}");
            return;
        }

        // An ID holds no character that JSON escapes, so what is written here is what the file wrote.
        if (IsClean)
        {
            writer.WriteStringValue(written);
        }
    }

    private bool IsNumber(string path, ContentValue value)
    {
        if (value.Kind == ContentValueKind.Number)
        {
            return true;
        }

        Fault(ContentErrorKind.WrongFieldType, value.Where, path,
            $"a number was wanted, {Written(value.Kind)} is here");
        return false;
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
            Ids = [typeId.ToString(), id.ToString(), fieldPath],
        });
    }

    // The def type, the def's ID and then the field path: what every fault of a bound field is about.
    private static string FieldPathOf(ContentError fault) => fault.Ids[^1];

    // The loader has read these two off the def before it knows which def type this is, so they are not
    // the def type's to have and not unknown fields either (progress.md, T3: the def file layout).
    private static bool IsTheLoaders(string name)
        => string.Equals(name, ReservedFieldNames.Type, StringComparison.Ordinal)
        || string.Equals(name, ReservedFieldNames.Id, StringComparison.Ordinal);

    private static JsonPropertyInfo? PropertyNamed(JsonTypeInfo defType, string name)
    {
        foreach (var property in defType.Properties)
        {
            if (string.Equals(property.Name, name, StringComparison.Ordinal))
            {
                return property;
            }
        }

        return null;
    }

    private static string Join(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

    private static string Written(ContentValueKind kind) => kind switch
    {
        ContentValueKind.Record => "a record",
        ContentValueKind.Array => "a list",
        ContentValueKind.Text => "text",
        ContentValueKind.Number => "a number",
        ContentValueKind.True => "true",
        ContentValueKind.False => "false",
        _ => "nothing at all",
    };
}
