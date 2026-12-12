// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Serialization;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Reads a reference field of a def as the dense ID of the def it names: the <c>pack:name</c> the file wrote,
/// looked up among the slots of this load. One converter is one load, because the number a name resolves to
/// belongs to that load alone (design section 4.3).
/// </summary>
/// <remarks>
/// A name no pack of the load declares reads as <see cref="ContentRef.None"/>, and the reference stage then
/// reports it from the names the check recorded: a load with an unresolved reference publishes no defs and no
/// database at all (<see cref="ContentLoad"/>), so no world ever holds one.
/// </remarks>
internal sealed class ContentRefJsonConverter(DefSlots slots) : JsonConverter<ContentRef>
{
    public override ContentRef Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // The check accepted this value as a well-formed pack:name and wrote it across as its own bytes
        // (DefBinding.WriteReference), so there is nothing left to tell apart here.
        var target = new NamespacedId(reader.GetString()!);
        return slots.TryGetSlot(target, out var slot) ? ContentRef.Of(slot) : ContentRef.None;
    }

    public override void Write(Utf8JsonWriter writer, ContentRef value, JsonSerializerOptions options) =>
        throw new NotSupportedException(
            "A dense ID means nothing outside the run that assigned it, so a reference is never written back "
            + "as one. What a save or a log carries is the ID table beside it.");
}
