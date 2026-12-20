// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Economicon.Core;

namespace Economicon.Content;

// The half of a def's walk that reads one value: what each kind of field accepts, what it is told when the
// file wrote something else, and the bytes that go into the hand-off. Apart from DefBinding.cs, which walks
// the def's fields, so neither file outgrows the length the guard scan allows.
internal sealed partial class DefBinding
{
    // Every kind the registry accepts, and it accepts nothing else, so there is no other case to meet.
    // merged is the field's own merged fields when both trees wrote a record there, and null otherwise.
    private void WriteValue(DefValue holds, FieldPath at, ContentValue value, MergedFields? merged)
    {
        switch (holds.Kind)
        {
            case DefFieldKind.Whole:
                WriteWhole(at, value);
                break;

            case DefFieldKind.Step:
                WriteStep(at, value);
                break;

            case DefFieldKind.Truth:
                WriteTruth(at, value);
                break;

            case DefFieldKind.Text:
                WriteText(at, value, "text");
                break;

            // A rule is one text value whatever it says, also when it is a single number, so there is one
            // path and one position rule for every rule a pack writes (progress.md, T1). Parsing it is
            // stage (d)'s, which runs when every def of the set has bound.
            case DefFieldKind.Rule:
                WriteText(at, value, "a rule, written as text,");
                break;

            case DefFieldKind.Reference:
                WriteReference(at, value);
                break;

            case DefFieldKind.List:
                WriteList(holds.Item!, at, value);
                break;

            // A modifier and an effect are records of a target, a kind, a value and an optional gate, so the
            // walk that checks a nested record checks them too and each of their parts keeps its own place.
            default:
                WriteRecord(holds.Record!, at, value, merged);
                break;
        }
    }

    private void WriteRecord(JsonTypeInfo record, FieldPath at, ContentValue value, MergedFields? merged)
    {
        // Already a record in both of the trees that were merged here, or the merge would have refused the
        // pair, so there is nothing left to check about its kind.
        if (merged is { } fields)
        {
            Check(record, new WrittenFields(fields), at);
            return;
        }

        if (value.Kind != ContentValueKind.Record)
        {
            Fault(ContentErrorKind.WrongFieldType, value.Where, at.Text,
                $"a record was wanted, {Written(value.Kind)} is here");
            return;
        }

        Check(record, new WrittenFields(value), at);
    }

    private void WriteList(DefValue item, FieldPath at, ContentValue value)
    {
        if (value.Kind != ContentValueKind.Array)
        {
            Fault(ContentErrorKind.WrongFieldType, value.Where, at.Text,
                $"a list was wanted, {Written(value.Kind)} is here");
            return;
        }

        if (value.ChildCount > DefSet.MaxListLength)
        {
            Fault(ContentErrorKind.ListTooLong, value.Where, at.Text,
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
            var written = value.Child(index);
            var itemAt = at.Item(index);
            _positions.Add(new BoundField(itemAt.Text, written.Where));

            // A list is replaced whole, never item by item, so no item of one is ever a merge of two.
            WriteValue(item, itemAt, written, null);
        }

        if (IsClean)
        {
            writer.WriteEndArray();
        }
    }

    private void WriteWhole(FieldPath at, ContentValue value)
    {
        if (!IsNumber(at, value))
        {
            return;
        }

        if (!NumberText.TryParseWhole(TextOf(value), out var whole, out var reason))
        {
            Fault(ContentErrorKind.MalformedNumber, value.Where, at.Text,
                $"'{value.Text}' is not a count: {NumberText.SaidPlainly(reason)}");
            return;
        }

        if (IsClean)
        {
            writer.WriteNumberValue(whole);
        }
    }

    private void WriteStep(FieldPath at, ContentValue value)
    {
        if (!IsNumber(at, value))
        {
            return;
        }

        if (!NumberText.TryParseFixed64(TextOf(value), out var step, out var reason))
        {
            Fault(ContentErrorKind.MalformedNumber, value.Where, at.Text,
                $"'{value.Text}' is not a number here: {NumberText.SaidPlainly(reason)}");
            return;
        }

        // The raw step, so the converter on the other side reads one integer and no text twice.
        if (IsClean)
        {
            writer.WriteNumberValue(step.Raw);
        }
    }

    private void WriteTruth(FieldPath at, ContentValue value)
    {
        if (value.Kind is not (ContentValueKind.True or ContentValueKind.False))
        {
            Fault(ContentErrorKind.WrongFieldType, value.Where, at.Text,
                $"true or false was wanted, {Written(value.Kind)} is here");
            return;
        }

        if (IsClean)
        {
            writer.WriteBooleanValue(value.Kind == ContentValueKind.True);
        }
    }

    private void WriteText(FieldPath at, ContentValue value, string wanted)
    {
        if (value.Kind != ContentValueKind.Text)
        {
            Fault(ContentErrorKind.WrongFieldType, value.Where, at.Text,
                $"{wanted} was wanted, {Written(value.Kind)} is here");
            return;
        }

        var written = value.QuotedText;
        var bytes = DecodedTextBytes(value);
        if (bytes > DefSet.MaxTextBytes)
        {
            Fault(ContentErrorKind.TextTooLong, value.Where, at.Text,
                FormattableString.Invariant(
                    $"a text value holds at most {DefSet.MaxTextBytes} bytes; this one holds {bytes}"));
            return;
        }

        // The text exactly as the file wrote it, quotes and escapes included: the escapes are the
        // platform's to resolve when the hand-off is read, so no text is escaped or unescaped twice and
        // a value with no escape in it is copied straight across. The limit counts the decoded text, so
        // the same value has the same length however a file escapes it.
        if (IsClean)
        {
            writer.WriteRawValue(written);
        }
    }

    private static int DecodedTextBytes(ContentValue value)
    {
        // Unescaped text already holds exactly its decoded UTF-8 bytes, so the common case allocates nothing.
        if (!value.RawText.Contains((byte)'\\'))
        {
            return value.RawText.Length;
        }

        var reader = new Utf8JsonReader(value.QuotedText);
        reader.Read();
        return Encoding.UTF8.GetByteCount(reader.GetString()!);
    }

    private void WriteReference(FieldPath at, ContentValue value)
    {
        if (value.Kind != ContentValueKind.Text)
        {
            Fault(ContentErrorKind.WrongFieldType, value.Where, at.Text,
                $"a reference of the form 'pack:name' was wanted, {Written(value.Kind)} is here");
            return;
        }

        // Checked as the characters of the file's own bytes: a pack of 20,000 defs holds tens of thousands
        // of references, and a string of each is a string a load pays a collection for (progress.md, T10).
        var reason = NamespacedId.ReasonItIsNotAnId(TextOf(value));
        if (reason is not null)
        {
            Fault(ContentErrorKind.WrongFieldType, value.Where, at.Text,
                $"'{value.Text}' is not a reference of the form 'pack:name': {reason}");
            return;
        }

        // An ID holds no character that JSON escapes, so what is written here is what the file wrote: its
        // own bytes, quotes included, so nothing is encoded a second time.
        if (IsClean)
        {
            // The name the reference stage reports an unresolved target by, which the record itself no
            // longer holds now that it holds the target's dense ID (progress.md, T7).
            _references.Add(new BoundReference(at.Text, TargetNamed(TextOf(value))));
            writer.WriteRawValue(value.QuotedText);
        }
    }

    /// <summary>Reuse the ID of any previous declaration, operation or reference with this name.</summary>
    public NamespacedId Share(string text) =>
        _targets.TryGetValue(text, out var target) ? target : Remember(text);

    /// <summary>The bound references and entries keep their IDs when the lookup is discarded.</summary>
    public void ReleaseNames() => _targets = new(StringComparer.Ordinal);

    private NamespacedId TargetNamed(ReadOnlySpan<char> text) =>
        _targets.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(text, out var target)
            ? target
            : Remember(text.ToString());

    private NamespacedId Remember(string text)
    {
        var found = new NamespacedId(text);
        _targets.Add(text, found);
        return found;
    }

    // A value's text as characters, in the walk's own buffer where it fits, so reading 200,000 numbers and
    // tens of thousands of references out of a pack makes no string at all. A text too long for the buffer
    // is past every limit the grammar allows and is going to be refused, so there it is copied once and
    // refused in the ordinary way.
    private ReadOnlySpan<char> TextOf(ContentValue value)
    {
        var written = value.RawText;
        if (written.Length > _text.Length)
        {
            return value.Text;
        }

        return _text.AsSpan(0, Encoding.UTF8.GetChars(written, _text));
    }

    private bool IsNumber(FieldPath at, ContentValue value)
    {
        if (value.Kind == ContentValueKind.Number)
        {
            return true;
        }

        Fault(ContentErrorKind.WrongFieldType, value.Where, at.Text,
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
