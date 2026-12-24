// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace IdleGame.Presentation;

/// <summary>
/// What one save slot holds, as a screen lists it and an agent reads it: taken from the head of the slot's
/// file, with no world built and nothing restored.
/// </summary>
/// <param name="Slot">Which slot this is.</param>
/// <param name="Tick">The tick the game was at, or null for a slot holding nothing or holding a refused file.</param>
/// <param name="WrittenAt">When the file was last written, or null for a slot holding nothing.</param>
/// <param name="Bytes">How big the file is, or zero for a slot holding nothing.</param>
/// <param name="Refused">
/// What is wrong with the file, naming the slot, or null where the slot holds a save this build reads.
/// </param>
public sealed record SavedSlot(int Slot, long? Tick, DateTimeOffset? WrittenAt, long Bytes, string? Refused)
{
    /// <summary>Writes the slot as one JSON object, which is how an agent reads what a slot holds.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
    public void Write(Utf8JsonWriter json)
    {
        ArgumentNullException.ThrowIfNull(json);
        json.WriteStartObject();
        json.WriteNumber("slot", this.Slot);
        if (this.Tick is { } tick)
        {
            json.WriteNumber("tick", tick);
        }
        else
        {
            json.WriteNull("tick");
        }

        if (this.WrittenAt is { } written)
        {
            json.WriteString("writtenAt", written.UtcDateTime);
        }
        else
        {
            json.WriteNull("writtenAt");
        }

        json.WriteNumber("bytes", this.Bytes);
        if (this.Refused is { } refused)
        {
            json.WriteString("refused", refused);
        }
        else
        {
            json.WriteNull("refused");
        }

        json.WriteEndObject();
    }
}
