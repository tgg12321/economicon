// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// Writes the faults of a pack set through the engine's own JSON form (<see cref="ContentError.WriteJson"/>),
/// so this tool's output is the one form every loading stage reports through rather than a second copy of it
/// that could drift. Nothing reads faults back: <c>econ</c> only prints them.
/// </summary>
internal sealed class ContentFaultsJson : JsonConverter<ImmutableArray<ContentError>>
{
    public override ImmutableArray<ContentError> Read(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        throw new NotSupportedException("econ writes content faults and never reads them back");

    public override void Write(
        Utf8JsonWriter writer, ImmutableArray<ContentError> value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);

        writer.WriteStartArray();
        foreach (var fault in value)
        {
            fault.WriteJson(writer);
        }

        writer.WriteEndArray();
    }
}
