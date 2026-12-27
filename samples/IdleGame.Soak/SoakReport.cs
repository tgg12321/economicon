// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace IdleGame.Soak;

/// <summary>
/// What a whole soak came to: the range it was asked for, the ticks each seed was asked to play, and one row
/// for each seed and bot in the order they were played. A nightly job reads this to say whether the soak
/// passed and, where it did not, which seed to look at.
/// </summary>
/// <param name="FirstSeed">The first seed of the range the soak played.</param>
/// <param name="LastSeed">The last seed of that range.</param>
/// <param name="Ticks">How many ticks each seed was asked to play.</param>
/// <param name="Played">One row per seed and bot, in the order they were played.</param>
internal sealed record SoakReport(
    ulong FirstSeed, ulong LastSeed, long Ticks, ImmutableArray<PlayedSeed> Played)
{
    /// <summary>How many hexadecimal digits a state hash is written with.</summary>
    private const int HexDigitsOfAHash = 16;

    /// <summary>How many of the soak's rows broke a rule, which is none in a soak that passed.</summary>
    public int Broke
    {
        get
        {
            var broke = 0;
            foreach (var row in this.Played)
            {
                if (row.Broken is not null)
                {
                    broke++;
                }
            }

            return broke;
        }
    }

    /// <summary>The report as one line of JSON, written by hand so no reflecting serializer is needed.</summary>
    public string ToJson()
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteNumber("firstSeed", this.FirstSeed);
            json.WriteNumber("lastSeed", this.LastSeed);
            json.WriteNumber("ticks", this.Ticks);
            json.WriteNumber("broke", this.Broke);
            json.WriteStartArray("seeds");
            foreach (var row in this.Played)
            {
                WriteTheSeed(json, row);
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    private static void WriteTheSeed(Utf8JsonWriter json, PlayedSeed row)
    {
        json.WriteStartObject();
        json.WriteNumber("seed", row.Seed);
        json.WriteString("bot", row.Bot);
        json.WriteNumber("ticksPlayed", row.TicksPlayed);
        json.WriteNumber("restarts", row.Restarts);
        json.WriteNumber("commandsRefused", row.CommandsRefused);
        json.WriteNumber("invariantChecks", row.InvariantChecks);
        json.WriteNumber("peakCoins", row.PeakCoins);
        json.WriteNumber("peakStock", row.PeakStock);
        WriteTheHash(json, "finalStateHash", row.FinalStateHash);
        if (row.Broken is { } broken)
        {
            json.WriteStartObject("brokenRule");
            json.WriteString("invariant", broken.Invariant);
            json.WriteString("source", broken.Source);
            json.WriteString("module", broken.Module);
            json.WriteNumber("tick", broken.Tick);
            json.WriteString("message", broken.Message);
            json.WriteEndObject();
        }
        else
        {
            json.WriteNull("brokenRule");
        }

        json.WriteEndObject();
    }

    // The same sixteen lowercase hexadecimal digits the engine's own reports write a hash with, so a soak's
    // hash and a run's can be compared by eye and by a script.
    private static void WriteTheHash(Utf8JsonWriter json, string field, ulong hash)
    {
        Span<char> hex = stackalloc char[HexDigitsOfAHash];
        if (!hash.TryFormat(hex, out _, "x16", CultureInfo.InvariantCulture))
        {
            throw new InvalidOperationException($"A 64-bit hash does not fit {HexDigitsOfAHash} hex digits.");
        }

        json.WriteString(field, hex);
    }
}
