// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.UI;

/// <summary>
/// Writes what a theme's styles are drawn with as JSON, so an agent can see which font number and which
/// icon texture each style came out with, and whether the picture arrived, without a window to look at. What
/// the styles themselves resolved to is <see cref="ResolvedThemeJson"/>'s, and how far a font got towards a
/// face is <see cref="FontLibraryJson"/>'s.
/// </summary>
public static class ThemeArtJson
{
    /// <summary>
    /// Writes the theme's art as one JSON object: its ID, and every style's font and icon, by number.
    /// </summary>
    /// <param name="theme">The resolved theme the art was looked up for.</param>
    /// <param name="art">The art looked up for it.</param>
    /// <param name="output">
    /// The stream to write to, which the caller owns: this neither closes it nor rewinds it, and leaves it
    /// positioned after the last byte written.
    /// </param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static void Write(ResolvedTheme theme, ThemeArt art, Stream output)
    {
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(art);
        ArgumentNullException.ThrowIfNull(output);

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteString("theme", theme.Theme.ToString());
        writer.WriteStartArray("styles");
        for (var style = 0; style < theme.Count; style++)
        {
            writer.WriteStartObject();
            writer.WriteNumber("style", style);
            writer.WriteString("widget", theme.WidgetOf(style).ToString());
            writer.WriteString("styleClass", theme.StyleClassOf(style) ?? "");
            WriteFont(writer, theme, art, style);
            WriteIcon(writer, art, style);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    // The ID the style named and the number its glyphs are asked for by, which is -1 both where the style
    // names no font and where it names one nothing registered: the ID beside it says which of the two.
    private static void WriteFont(Utf8JsonWriter writer, ResolvedTheme theme, ThemeArt art, int style)
    {
        writer.WriteStartObject("font");
        writer.WriteString("id", theme.Style(style).Font?.ToString());
        writer.WriteNumber("number", art.FontOf(style));
        writer.WriteEndObject();
    }

    // Null where the style names no icon or names one no pack holds; otherwise the texture asked for, with
    // whether its pixels have reached the GPU and why they could not, which is what a missing icon comes to.
    private static void WriteIcon(Utf8JsonWriter writer, ThemeArt art, int style)
    {
        if (art.IconOf(style) is not { } icon)
        {
            writer.WriteNull("icon");
            return;
        }

        writer.WriteStartObject("icon");
        writer.WriteString("id", icon.Id.ToString());
        writer.WriteBoolean("ready", icon.IsReady);
        writer.WriteString("failure", icon.Failure?.Message);
        writer.WriteEndObject();
    }
}
