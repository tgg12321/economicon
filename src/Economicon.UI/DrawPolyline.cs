// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// A line of a UI draw list: one chart series, as a slice of the list's line points joined end to end.
/// </summary>
/// <remarks>
/// The points are in pixels of the target rather than the logical units a quad is placed in, because what
/// draws a line has already chosen the pixel each of its points falls on: a chart series is reduced to the
/// pixel columns of its plot, and rounding those columns back to logical units would undo the choice. For
/// the same reason the width is in pixels, which is what a theme's width in logical units comes to at the
/// scale the frame is drawn at.
/// </remarks>
/// <param name="FirstPoint">Where the line's points start in <see cref="UiDrawList.LinePoints"/>.</param>
/// <param name="PointCount">How many of them there are, never fewer than 2.</param>
/// <param name="Width">How wide the line is drawn, in pixels.</param>
/// <param name="Tint">The colour it is drawn in, alpha premultiplied, as a sprite's tint is.</param>
/// <param name="Clip">Which of <see cref="UiDrawList.Clips"/> it is drawn under.</param>
/// <param name="SortKey">
/// Which layer of the frame it is drawn in: <see cref="UiDrawList.TheScreen"/>, or
/// <see cref="UiDrawList.OverTheWholeFrame"/> for what a kind draws over the whole frame. The renderer draws
/// a pass from the lowest key to the highest, so a layer covers every quad, line and glyph run of the one
/// below it however the drawer walked them.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct DrawPolyline(
    int FirstPoint, int PointCount, float Width, Rgba Tint, int Clip, int SortKey);
