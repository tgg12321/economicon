// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;

namespace IdleGame.Presentation;

/// <summary>
/// What a run made of the time its saved game was put down for, as a screen shows it and an agent reads it:
/// the slot it carried on from, when that slot was written, how long the clock says it was away, how much of
/// that the cap carries on for, and how far the catch-up got.
/// </summary>
/// <param name="Slot">The slot the game was carried on from, or null where the run started a new game.</param>
/// <param name="Refused">What was wrong with the slot, or null where it loaded or none was asked for.</param>
/// <param name="SavedAt">When the slot's file was written, or null where there was no file to read.</param>
/// <param name="AwaySeconds">How long the clock says the game was put down for, in seconds.</param>
/// <param name="CapSeconds">The longest absence this run carries on for, in seconds.</param>
/// <param name="TicksMissed">The ticks the game missed, which is the time away capped, at the game's rate.</param>
/// <param name="TicksRun">How many of the missed ticks have been run.</param>
/// <param name="TicksLeft">How many of the missed ticks have not been run, which a stop leaves standing.</param>
/// <param name="Slices">How many slices the missed ticks were run in.</param>
/// <param name="Stopped">Whether the catch-up was asked to stop before it had run every missed tick.</param>
public sealed record TimeAwayShown(
    int? Slot,
    string? Refused,
    DateTimeOffset? SavedAt,
    double AwaySeconds,
    int CapSeconds,
    long TicksMissed,
    long TicksRun,
    long TicksLeft,
    int Slices,
    bool Stopped)
{
    /// <summary>Writes the time away as one JSON object, under the property name the caller gives.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
    public void Write(Utf8JsonWriter json, string property)
    {
        ArgumentNullException.ThrowIfNull(json);
        json.WriteStartObject(property);
        WriteOrNull(json, "slot", this.Slot);
        if (this.Refused is { } refused)
        {
            json.WriteString("refused", refused);
        }
        else
        {
            json.WriteNull("refused");
        }

        if (this.SavedAt is { } savedAt)
        {
            json.WriteString("savedAt", savedAt.ToString("O", CultureInfo.InvariantCulture));
        }
        else
        {
            json.WriteNull("savedAt");
        }

        json.WriteNumber("awaySeconds", this.AwaySeconds);
        json.WriteNumber("capSeconds", this.CapSeconds);
        json.WriteNumber("ticksMissed", this.TicksMissed);
        json.WriteNumber("ticksRun", this.TicksRun);
        json.WriteNumber("ticksLeft", this.TicksLeft);
        json.WriteNumber("slices", this.Slices);
        json.WriteBoolean("stopped", this.Stopped);
        json.WriteEndObject();
    }

    private static void WriteOrNull(Utf8JsonWriter json, string property, int? number)
    {
        if (number is { } value)
        {
            json.WriteNumber(property, value);
        }
        else
        {
            json.WriteNull(property);
        }
    }
}
