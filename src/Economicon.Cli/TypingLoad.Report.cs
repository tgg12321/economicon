// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// What a frame of the typing screen answered, laid out and drew, for a scenario's report and for an agent
/// reading the scene without a window (goal.md, <c>Performance</c>).
/// </summary>
/// <remarks>
/// Counts only. What was typed, what the field holds and what any clipboard holds are the player's and never
/// leave the screen: a field's text is presentation state, not saved, hashed or sent (goal.md,
/// <c>Decisions already made</c>), and a report an agent reads is the one place it would otherwise leak.
/// </remarks>
public sealed partial class TypingLoad
{
    /// <summary>What a pass leaves behind, in words, for a scenario to report.</summary>
    public string Produced => FormattableString.Invariant(
        $"{_framesRun} frames of {_tree.Count} widgets in {_panels.Panels} panels of every kind, a character typed and the focus moved each frame, {_charactersTheFieldTook} characters reaching the field over {_focusMoves} focus moves round {FocusStops} widgets that take the keyboard, {_scene.LastText.GlyphsDrawn} glyphs drawn in {UiDrawCalls} interface draw calls");

    /// <summary>
    /// What the pass got wrong, each in one line, or nothing: the scene's budget is that a typed character
    /// and a focus move are in the first frame begun after them, and each frame begins after one of each, so
    /// a pass that answered fewer than it ran frames answered one late or not at all (goal.md of
    /// work/m5-keyboard-text-entry, <c>Performance</c>).
    /// </summary>
    internal IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        if (_charactersTyped != _framesRun)
        {
            faults.Add(FormattableString.Invariant(
                $"{_charactersTyped} typed characters arrived over {_framesRun} frames, each of which began after one."));
        }

        if (_focusMoves != _framesRun)
        {
            faults.Add(FormattableString.Invariant(
                $"The focus moved in {_focusMoves} of {_framesRun} frames, each of which began after a press that moves it."));
        }

        return faults;
    }

    /// <summary>
    /// What the last frame answered, laid out and drew, as one JSON object, or the JSON <c>null</c> before
    /// the first frame: the widget the keyboard belonged to, the events the frame's buffer received and
    /// dropped, the glyph runs its layout rebuilt, and what it laid out and drew beside them. Built here and
    /// nowhere else, so a measured frame never pays for it.
    /// </summary>
    public string LastFrameJson
    {
        get
        {
            if (_frame == 0)
            {
                return "null";
            }

            using var json = new MemoryStream();
            using (var writer = new Utf8JsonWriter(json))
            {
                writer.WriteStartObject();
                writer.WriteNumber("frame", _frame - 1);
                writer.WriteNumber("widgets", _tree.Count);
                writer.WriteNumber("panels", _panels.Panels);
                writer.WriteNumber("focusedWidget", _tree.Focused);
                writer.WriteNumber("focusStops", FocusStops);
                writer.WriteNumber("eventsReceived", _eventsReceived);
                writer.WriteNumber("eventsDropped", _eventsDropped);
                writer.WriteNumber("charactersTyped", _charactersTyped);
                writer.WriteNumber("charactersTheFieldTook", _charactersTheFieldTook);
                writer.WriteNumber("charactersInTheField", _field.Editable.Length);
                writer.WriteNumber("focusMoves", _focusMoves);
                writer.WriteNumber("widgetsLaidOut", _tree.WidgetsLaidOutAgain);
                writer.WriteNumber("rowsLaidOut", _panels.RowsLaidOut());
                writer.WriteNumber("glyphRunsRebuilt", _tree.GlyphRunsRebuilt);
                writer.WriteNumber("uiDrawCalls", UiDrawCalls);
                writer.WriteNumber("hitTests", _tree.HitTests);
                writer.WriteNumber("staleSweeps", _tree.StaleSweeps);
                writer.WriteNumber("glyphsDrawn", _scene.LastText.GlyphsDrawn);
                writer.WriteNumber("quads", _list.Quads.Length);
                writer.WriteNumber("glyphRuns", _list.GlyphRuns.Length);
                writer.WriteNumber("glyphs", _list.Glyphs.Length);
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(json.ToArray());
        }
    }
}
