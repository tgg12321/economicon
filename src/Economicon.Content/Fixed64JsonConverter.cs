// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Serialization;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Reads a <see cref="Fixed64"/> from the raw step on the binder's hand-off, not from a content file's
/// decimal text: the binder has already read that text exactly and written the step it names, so the number
/// is never read twice and never through anything but integers.
/// </summary>
internal sealed class Fixed64JsonConverter : JsonConverter<Fixed64>
{
    public override Fixed64 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => Fixed64.FromRaw(reader.GetInt64());

    public override void Write(Utf8JsonWriter writer, Fixed64 value, JsonSerializerOptions options)
        => writer.WriteNumberValue(value.Raw);
}
