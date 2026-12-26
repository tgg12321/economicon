// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.UI;

/// <summary>
/// Writes where a switch of the look and the wording has got as JSON, so an agent can see which set is in
/// use, how many frames the switch took, how much of it is warmed and what a refused load reported, without a
/// window to look at. What the styles themselves resolved to is <see cref="ResolvedThemeJson"/>'s and what
/// they are drawn with is <see cref="ThemeArtJson"/>'s.
/// </summary>
public static class PresentationSwitchJson
{
    /// <summary>Writes the switch as one JSON object.</summary>
    /// <param name="switching">The switch to report on.</param>
    /// <param name="output">
    /// The stream to write to, which the caller owns: this neither closes it nor rewinds it, and leaves it
    /// positioned after the last byte written.
    /// </param>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    public static void Write(PresentationSwitch switching, Stream output)
    {
        ArgumentNullException.ThrowIfNull(switching);
        ArgumentNullException.ThrowIfNull(output);

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteString("state", NameOf(switching.State));
        writer.WriteNumber("framesTaken", switching.FramesTaken);
        writer.WriteNumber("glyphsToWarm", switching.GlyphsToWarm);
        writer.WriteNumber("glyphsWarmed", switching.GlyphsWarmed);
        writer.WriteNumber("refills", switching.Refills);
        WriteTheSetInUse(writer, switching.InUse);
        writer.WriteStartArray("faults");
        foreach (var fault in switching.Faults)
        {
            fault.WriteJson(writer);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    /// <summary>The name a report writes a state under, which is what a tool matches on.</summary>
    /// <param name="state">The state to name.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="state"/> is no state of a switch.</exception>
    public static string NameOf(SwitchState state) => state switch
    {
        SwitchState.Settled => "settled",
        SwitchState.Loading => "loading",
        SwitchState.Warming => "warming",
        SwitchState.Refused => "refused",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "No switch is in that state."),
    };

    // Null before the first switch finished, which is what a game that has loaded nothing yet looks like.
    // Internal, because a reload's own report names the same set under the same key (PresentationReloadJson).
    internal static void WriteTheSetInUse(Utf8JsonWriter writer, PresentationSet? set)
    {
        if (set is null)
        {
            writer.WriteNull("inUse");
            return;
        }

        writer.WriteStartObject("inUse");
        writer.WriteString("theme", set.Theme.Theme.ToString());
        writer.WriteString("language", set.Language);
        writer.WriteNumber("styles", set.Theme.Count);
        writer.WriteEndObject();
    }
}
