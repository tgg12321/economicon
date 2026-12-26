// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.InteropServices;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// What one frame of interface cost, so an agent can see without a window that a frame did only the work it
/// had to: the pointer moving over a screen lays nothing out and rebuilds no text, and a screen that stood
/// still draws in the same few calls.
/// </summary>
/// <param name="WidgetsLaidOut">
/// How many widgets the frame's layout laid out again, which is <see cref="WidgetTree.WidgetsLaidOutAgain"/>.
/// </param>
/// <param name="GlyphRunsRebuilt">
/// How many glyph runs that layout built again, which is <see cref="WidgetTree.GlyphRunsRebuilt"/>.
/// </param>
/// <param name="RowsLaidOut">
/// How many rows of the widgets whose content is rows that layout laid out again, which is
/// <see cref="WidgetTree.RowsLaidOut"/>: a table of ten thousand rows counts the few dozen its area shows.
/// </param>
/// <param name="RowsDrawn">
/// How many of those rows the frame's draw list holds, which is <see cref="WidgetTree.RowsDrawn"/>: the rows
/// on show, counted again on a frame that laid none of them out.
/// </param>
/// <param name="UiDrawCalls">How many times the frame's interface pass told the GPU to draw.</param>
/// <param name="HitTests">
/// How many points the frame tested the screen at, which is <see cref="WidgetTree.HitTests"/>.
/// </param>
/// <param name="FocusedWidget">
/// The widget the keyboard belonged to, which is <see cref="WidgetTree.Focused"/>, or
/// <see cref="WidgetTree.NoWidget"/> when none did. Not a cost but the one thing about a frame of keys that
/// nothing else shows: an agent reading this sees which widget a typed key would have reached.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct UiFrameReport(
    int WidgetsLaidOut,
    int GlyphRunsRebuilt,
    int RowsLaidOut,
    int RowsDrawn,
    int UiDrawCalls,
    int HitTests,
    int FocusedWidget)
{
    /// <summary>
    /// What the frame <paramref name="tree"/> just laid out, drew and was pointed at cost, and which widget
    /// holds its keyboard, with the draw calls from <paramref name="ui"/>, which is the frame report's own
    /// <see cref="RenderPass.Ui"/> entry.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="tree"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="ui"/> is a report of another pass.</exception>
    public static UiFrameReport Of(WidgetTree tree, PassReport ui)
    {
        ArgumentNullException.ThrowIfNull(tree);
        if (ui.Pass != RenderPass.Ui)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The interface's draw calls are the {0} pass's, and this is a report of the {1} pass.",
                    RenderPass.Ui,
                    ui.Pass),
                nameof(ui));
        }

        return new UiFrameReport(
            tree.WidgetsLaidOutAgain,
            tree.GlyphRunsRebuilt,
            tree.RowsLaidOut,
            tree.RowsDrawn,
            ui.DrawCalls,
            tree.HitTests,
            tree.Focused);
    }
}
