// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Economicon.Content;

/// <summary>
/// Reads one kind of rule off the binder's hand-off, which carries the text exactly as the def file wrote it,
/// quotes and escapes included. The resolved text is what the parser reads; the escapes are kept only as the
/// columns they took, so a fault in a rule written with one still points at the character itself.
/// </summary>
internal abstract class WrittenRuleJsonConverter<TRule> : JsonConverter<TRule>
    where TRule : WrittenRule
{
    public override TRule Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString()!;

        // Only a rule written with an escape pays for the columns, or for a text of its own to count them in.
        var columns = reader.ValueIsEscaped
            ? RuleColumns.Of(Encoding.UTF8.GetString(AsWritten(ref reader)), text.Length)
            : default;
        return Of(text, columns);
    }

    public override void Write(Utf8JsonWriter writer, TRule value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);
        writer.WriteStringValue(value.Text);
    }

    protected abstract TRule Of(string text, RuleColumns columns);

    private static ReadOnlySpan<byte> AsWritten(ref Utf8JsonReader reader) =>
        reader.HasValueSequence ? BuffersExtensions.ToArray(reader.ValueSequence) : reader.ValueSpan;
}
