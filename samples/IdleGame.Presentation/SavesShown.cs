// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace IdleGame.Presentation;

/// <summary>
/// What a run's saving came to, as a screen shows it and an agent reads it: where the saves live, how often
/// the game saves itself, how many saves were written, what a save that failed threw, and what every slot
/// holds.
/// </summary>
/// <param name="Folder">The folder the slots live in.</param>
/// <param name="AutosaveSeconds">How often the game saves itself, or zero where its own timer is off.</param>
/// <param name="Written">How many saves the run wrote in full.</param>
/// <param name="Failure">What a save that could not be written threw, or null where none failed.</param>
/// <param name="Slots">What every slot holds, in slot order.</param>
public sealed record SavesShown(
    string Folder,
    int AutosaveSeconds,
    long Written,
    string? Failure,
    IReadOnlyList<SavedSlot> Slots)
{
    /// <summary>Writes the saving as one JSON object, under the property name the caller gives.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
    public void Write(Utf8JsonWriter json, string property)
    {
        ArgumentNullException.ThrowIfNull(json);
        json.WriteStartObject(property);
        json.WriteString("folder", this.Folder);
        json.WriteNumber("autosaveSeconds", this.AutosaveSeconds);
        json.WriteNumber("written", this.Written);
        if (this.Failure is { } failure)
        {
            json.WriteString("failure", failure);
        }
        else
        {
            json.WriteNull("failure");
        }

        json.WriteStartArray("slots");
        foreach (var slot in this.Slots)
        {
            slot.Write(json);
        }

        json.WriteEndArray();
        json.WriteEndObject();
    }
}
