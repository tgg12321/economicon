// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// Writes a resolved theme as JSON, so an agent can see every widget kind and style class the theme styles,
/// what each of their fields came out as, and which style def, pack, file and line each value came from,
/// without a window to look at.
/// </summary>
public static class ResolvedThemeJson
{
    /// <summary>
    /// Writes the theme as one JSON object: its ID, and every style it resolved to, by number.
    /// </summary>
    /// <param name="theme">The resolved theme to describe.</param>
    /// <param name="output">
    /// The stream to write to, which the caller owns: this neither closes it nor rewinds it, and leaves it
    /// positioned after the last byte written.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="theme"/> or <paramref name="output"/> is null.
    /// </exception>
    public static void Write(ResolvedTheme theme, Stream output)
    {
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(output);

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteString("theme", theme.Theme.ToString());
        writer.WriteStartArray("styles");
        for (var style = 0; style < theme.Count; style++)
        {
            writer.WriteStartObject();
            writer.WriteNumber("style", style);

            // Empty on the style a widget nothing styles gets, and empty where a style is the plain one of
            // its widget kind, so a tool reading this finds both fields on every style. A style class is
            // never empty itself: the load refuses one that is.
            writer.WriteString("widget", theme.WidgetOf(style).ToString());
            writer.WriteString("styleClass", theme.StyleClassOf(style) ?? "");
            WriteValues(writer, theme, style);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteValues(Utf8JsonWriter writer, ResolvedTheme theme, int style)
    {
        var resolved = theme.Style(style);
        writer.WriteStartObject("values");
        WriteColours(writer, theme, style, resolved);
        WriteText(writer, "font", resolved.Font?.ToString(), theme.SourceOf(style, StyleField.Font));
        WriteText(writer, "icon", resolved.Icon?.ToString(), theme.SourceOf(style, StyleField.Icon));
        WriteSize(writer, "fontSize", resolved.FontSize, theme.SourceOf(style, StyleField.FontSize));
        WriteSize(writer, "height", resolved.Height, theme.SourceOf(style, StyleField.Height));
        WriteSize(writer, "thickness", resolved.Thickness, theme.SourceOf(style, StyleField.Thickness));
        WriteSize(writer, "gap", resolved.Gap, theme.SourceOf(style, StyleField.Gap));
        WriteSize(writer, "wheelStep", resolved.WheelStep, theme.SourceOf(style, StyleField.WheelStep));
        WriteSize(writer, "delay", resolved.Delay, theme.SourceOf(style, StyleField.Delay));
        WritePadding(writer, resolved.Padding, theme.SourceOf(style, StyleField.Padding));
        WriteText(
            writer,
            "mainAlignment",
            resolved.MainAlignment is { } main ? ThemeLibrary.NameOf(main) : null,
            theme.SourceOf(style, StyleField.MainAlignment));
        WriteText(
            writer,
            "crossAlignment",
            resolved.CrossAlignment is { } across ? ThemeLibrary.NameOf(across) : null,
            theme.SourceOf(style, StyleField.CrossAlignment));
        writer.WriteEndObject();
    }

    private static void WriteColours(
        Utf8JsonWriter writer, ResolvedTheme theme, int style, ResolvedStyle resolved)
    {
        WriteColour(writer, "background", resolved.Background, theme.SourceOf(style, StyleField.Background));
        WriteColour(writer, "backdrop", resolved.Backdrop, theme.SourceOf(style, StyleField.Backdrop));
        WriteColour(writer, "surface", resolved.Surface, theme.SourceOf(style, StyleField.Surface));
        WriteColour(writer, "foreground", resolved.Foreground, theme.SourceOf(style, StyleField.Foreground));
        WriteColour(writer, "accent", resolved.Accent, theme.SourceOf(style, StyleField.Accent));
        WriteColour(
            writer,
            "hoveredSurface",
            resolved.HoveredSurface,
            theme.SourceOf(style, StyleField.HoveredSurface));
        WriteColour(
            writer,
            "disabledSurface",
            resolved.DisabledSurface,
            theme.SourceOf(style, StyleField.DisabledSurface));
        WriteColour(
            writer,
            "disabledForeground",
            resolved.DisabledForeground,
            theme.SourceOf(style, StyleField.DisabledForeground));
        WriteColour(
            writer,
            "selectedForeground",
            resolved.SelectedForeground,
            theme.SourceOf(style, StyleField.SelectedForeground));
        WriteColour(
            writer,
            "refusedSurface",
            resolved.RefusedSurface,
            theme.SourceOf(style, StyleField.RefusedSurface));
        WriteColour(writer, "caret", resolved.Caret, theme.SourceOf(style, StyleField.Caret));
        WriteColour(writer, "grid", resolved.Grid, theme.SourceOf(style, StyleField.Grid));
        WriteColour(
            writer, "composition", resolved.Composition, theme.SourceOf(style, StyleField.Composition));
    }

    // The premultiplied channels the engine draws with, which for an opaque colour is what the style file
    // wrote and for a colour with alpha is what that colour became.
    private static void WriteColour(Utf8JsonWriter writer, string field, Rgba? value, PackStyle? from)
    {
        if (value is not { } colour)
        {
            writer.WriteNull(field);
            return;
        }

        writer.WriteStartObject(field);
        writer.WriteString(
            "value",
            FormattableString.Invariant(
                $"#{colour.Red:x2}{colour.Green:x2}{colour.Blue:x2}{colour.Alpha:x2}"));
        WriteSource(writer, from);
        writer.WriteEndObject();
    }

    private static void WriteText(Utf8JsonWriter writer, string field, string? value, PackStyle? from)
    {
        if (value is null)
        {
            writer.WriteNull(field);
            return;
        }

        writer.WriteStartObject(field);
        writer.WriteString("value", value);
        WriteSource(writer, from);
        writer.WriteEndObject();
    }

    private static void WriteSize(Utf8JsonWriter writer, string field, int? value, PackStyle? from)
    {
        if (value is not { } pixels)
        {
            writer.WriteNull(field);
            return;
        }

        writer.WriteStartObject(field);
        writer.WriteNumber("value", pixels);
        WriteSource(writer, from);
        writer.WriteEndObject();
    }

    private static void WritePadding(Utf8JsonWriter writer, Padding? value, PackStyle? from)
    {
        if (value is not { } inset)
        {
            writer.WriteNull("padding");
            return;
        }

        writer.WriteStartObject("padding");
        writer.WriteStartObject("value");
        writer.WriteNumber("left", inset.Left);
        writer.WriteNumber("top", inset.Top);
        writer.WriteNumber("right", inset.Right);
        writer.WriteNumber("bottom", inset.Bottom);
        writer.WriteEndObject();
        WriteSource(writer, from);
        writer.WriteEndObject();
    }

    // Where the value came from: the style def that set it, the theme that style belongs to, and the pack,
    // file and line it was written on, which is what a modder chasing a value opens.
    private static void WriteSource(Utf8JsonWriter writer, PackStyle? from)
    {
        // A value and its source are recorded together, so a style with a value always has one.
        ArgumentNullException.ThrowIfNull(from);

        writer.WriteString("style", from.Id.ToString());
        writer.WriteString("theme", from.Theme.ToString());
        writer.WriteString("pack", from.Where.Pack);
        writer.WriteString("file", from.Where.Path);
        writer.WriteNumber("line", from.Where.Line);
    }
}
