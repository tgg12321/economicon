// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.UI;

/// <summary>
/// Writes the fonts a library holds as JSON, so an agent can see which fonts the engine was given, which of
/// them it can draw with, which pack file each came from, and how long each took to read, without a window
/// to look at.
/// </summary>
public static class FontLibraryJson
{
    /// <summary>Writes every registered font as one JSON object, in the order they were registered.</summary>
    /// <param name="fonts">The library to describe.</param>
    /// <param name="output">
    /// The stream to write to, which the caller owns: this neither closes it nor rewinds it, and leaves it
    /// positioned after the last byte written.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="fonts"/> or <paramref name="output"/> is null.
    /// </exception>
    public static void Write(FontLibrary fonts, Stream output)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(output);

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteStartArray("fonts");
        for (var number = 0; number < fonts.Count; number++)
        {
            var font = fonts.Registered(number);
            writer.WriteStartObject();
            writer.WriteNumber("font", number);
            writer.WriteString("id", font.Id.ToString());
            writer.WriteString("state", Said(font.State));

            // Empty where the caller handed the bytes over itself rather than naming a pack file, so a tool
            // reading this finds both fields on every font.
            writer.WriteString("pack", font.File?.Pack.Pack ?? "");
            writer.WriteString("file", font.File?.Path ?? "");
            writer.WriteNumber("microsecondsToLoad", font.MicrosecondsToLoad);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static string Said(FontState state) => state switch
    {
        FontState.Loading => "loading",
        FontState.Ready => "ready",
        FontState.Unreadable => "unreadable",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "No font is in that state."),
    };
}
