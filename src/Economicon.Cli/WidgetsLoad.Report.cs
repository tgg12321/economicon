// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// What a frame of the widget screen answered, laid out and drew, for a scenario's report and for an agent
/// reading the scene without a window (goal.md of work/m5-widgets, <c>Performance</c>).
/// </summary>
public sealed partial class WidgetsLoad
{
    /// <summary>What a pass leaves behind, in words, for a scenario to report.</summary>
    public string Produced => FormattableString.Invariant(
        $"{_framesRun} frames of {_tree.Count} widgets in {_panels.Panels} panels of every kind, the pointer hovering another widget each frame, {_tooltipsOpened} frames with a tooltip open, {_scene.LastText.GlyphsDrawn} glyphs drawn in {UiDrawCalls} interface draw calls");

    /// <summary>
    /// What the last frame answered, laid out and drew, as one JSON object, or the JSON <c>null</c> before
    /// the first frame: the widgets and rows it laid out, the tab headers the screen holds, the glyph runs it
    /// rebuilt, the hit tests the pointer cost and the draw calls its interface pass issued (goal.md,
    /// <c>Performance</c>). Built here and nowhere else, so a measured frame never pays for it.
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
                writer.WriteNumber("widgetsLaidOut", _tree.WidgetsLaidOutAgain);
                writer.WriteNumber("widgetsLaidOutOnTheFirstLayout", _widgetsLaidOutOnTheFirstLayout);
                writer.WriteNumber("rowsLaidOut", _panels.RowsLaidOut());
                writer.WriteNumber("tabsLaidOut", _panels.Panels * WidgetPanels.TabsPerPanel);
                writer.WriteNumber("glyphRunsRebuilt", _tree.GlyphRunsRebuilt);
                writer.WriteNumber("uiDrawCalls", UiDrawCalls);
                writer.WriteNumber("hitTests", _tree.HitTests);
                writer.WriteNumber("tooltipsOpened", _tooltipsOpened);
                writer.WriteBoolean("tooltipIsOpen", _tooltipIsOpen);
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
