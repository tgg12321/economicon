// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Economicon.Cli;

/// <summary>
/// Writes a compiled rule's printed form as the JSON it already is, so this tool shows what
/// <see cref="Economicon.Content.RulePrinter"/> prints rather than a second copy of that shape that could
/// drift from it. Nothing reads a compiled rule back: <c>econ</c> only prints it.
/// </summary>
internal sealed class PrintedRuleJson : JsonConverter<string>
{
    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        throw new NotSupportedException("econ writes compiled rules and never reads them back");

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteRawValue(value);
    }
}
