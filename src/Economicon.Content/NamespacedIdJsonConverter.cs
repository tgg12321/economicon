// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Serialization;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Reads a <see cref="NamespacedId"/> from the text on the binder's hand-off. The binder has already checked
/// the <c>pack:name</c> rule and reported the pack, file and line of any text that breaks it, so by here the
/// text is an ID.
/// </summary>
internal sealed class NamespacedIdJsonConverter : JsonConverter<NamespacedId>
{
    public override NamespacedId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => new(reader.GetString()!);

    public override void Write(Utf8JsonWriter writer, NamespacedId value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToString());
}
