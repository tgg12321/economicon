// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json.Serialization.Metadata;
using Economicon.Core;

namespace Economicon.Content;

// The half of a def's walk that reads one value: what each kind of field accepts, what it is told when the
// file wrote something else, and the bytes that go into the hand-off. Apart from DefBinding.cs, which walks
// the def's fields, so neither file outgrows the length the guard scan allows.
internal sealed partial class DefBinding
{
    // Every kind the registry accepts, and it accepts nothing else, so there is no other case to meet.
    private void WriteField(Type fieldType, string path, ContentValue value)
    {
        if (!_kinds.TryGetValue(fieldType, out var field))
        {
            field = DefFieldType.Of(fieldType, options);
            _kinds[fieldType] = field;
        }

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
            var itemPath = index < ItemIndices.Length
                ? string.Concat(path, "[", ItemIndices[index], "]")
                : FormattableString.Invariant($"{path}[{index}]");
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

        Span<char> digits = stackalloc char[LongestNumberText];
        if (!NumberText.TryParseWhole(TextOf(value, digits), out var whole, out var reason))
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

        Span<char> digits = stackalloc char[LongestNumberText];
        if (!NumberText.TryParseFixed64(TextOf(value, digits), out var step, out var reason))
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

        // An ID holds no character that JSON escapes, so what is written here is what the file wrote: its
        // own bytes, quotes included, so nothing is encoded a second time.
        if (IsClean)
        {
            writer.WriteRawValue(value.QuotedText);
        }
    }

    // A number's digits as characters, in the caller's own buffer where they fit, so reading 200,000 numbers
    // out of a pack makes no string at all. A text too long for the buffer is past every limit the parser
    // allows and is going to be refused, so there it is copied once and refused in the ordinary way.
    private static ReadOnlySpan<char> TextOf(ContentValue value, Span<char> buffer)
    {
        var written = value.RawText;
        if (written.Length > buffer.Length)
        {
            return value.Text;
        }

        return buffer[..Encoding.UTF8.GetChars(written, buffer)];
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
