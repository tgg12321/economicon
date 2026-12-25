// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace IdleGame.Presentation;

/// <summary>
/// What the run had on screen, as an agent reads it: which of the base pack's screens was on view, the look
/// and the language it was drawn in, how many widgets it holds, how its text got to the GPU, and the whole
/// widget tree in the engine's own shape so a click by ID can be aimed without a window
/// (.claude/rules/visibility.md).
/// </summary>
/// <param name="Screen">The <c>pack:name</c> of the screen on view, or null before one was shown.</param>
/// <param name="Look">The theme it is drawn in, or null before a switch put one on it.</param>
/// <param name="Language">The code of the language it is worded in, or null before a switch put one on it.</param>
/// <param name="Focused">
/// The ID of the widget the keyboard belongs to, or null when none does, so an agent playing by the keyboard
/// alone reads where the focus is out of each frame's report.
/// </param>
/// <param name="Widgets">How many widgets the screen holds, the root among them.</param>
/// <param name="GlyphsDrawn">How many glyphs of it the last frame drew.</param>
/// <param name="GlyphsPending">How many the last frame wanted and the atlas did not hold yet.</param>
/// <param name="Sprites">How many sprites the last frame's interface pass drew: its quads and its glyphs.</param>
/// <param name="DrawCalls">How many draw calls that pass took.</param>
/// <param name="Tree">
/// The screen as one JSON object, from the engine's own screen copy, or null before a frame laid it out.
/// Written raw into the report, so the run neither reads it nor reshapes it.
/// </param>
public sealed record ScreenShown(
    string? Screen,
    string? Look,
    string? Language,
    string? Focused,
    int Widgets,
    int GlyphsDrawn,
    int GlyphsPending,
    int Sprites,
    int DrawCalls,
    string? Tree)
{
    /// <summary>Writes this under <paramref name="property"/> of the object being written.</summary>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    public void Write(Utf8JsonWriter json, string property)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(property);
        json.WriteStartObject(property);
        json.WriteString("screen", this.Screen);
        json.WriteString("look", this.Look);
        json.WriteString("language", this.Language);
        json.WriteString("focused", this.Focused);
        json.WriteNumber("widgets", this.Widgets);
        json.WriteNumber("glyphsDrawn", this.GlyphsDrawn);
        json.WriteNumber("glyphsPending", this.GlyphsPending);
        json.WriteNumber("sprites", this.Sprites);
        json.WriteNumber("drawCalls", this.DrawCalls);
        json.WritePropertyName("tree");
        if (this.Tree is { } tree)
        {
            json.WriteRawValue(tree);
        }
        else
        {
            json.WriteNullValue();
        }

        json.WriteEndObject();
    }
}
