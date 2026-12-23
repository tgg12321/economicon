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
/// <param name="UiDrawCalls">How many times the frame's interface pass told the GPU to draw.</param>
/// <param name="HitTests">
/// How many points the frame tested the screen at, which is <see cref="WidgetTree.HitTests"/>.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct UiFrameReport(
    int WidgetsLaidOut,
    int GlyphRunsRebuilt,
    int UiDrawCalls,
    int HitTests)
{
    /// <summary>
    /// The four numbers of the frame <paramref name="tree"/> just laid out, drew and was pointed at, with the
    /// draw calls from <paramref name="ui"/>, which is the frame report's own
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
            tree.WidgetsLaidOutAgain, tree.GlyphRunsRebuilt, ui.DrawCalls, tree.HitTests);
    }
}
