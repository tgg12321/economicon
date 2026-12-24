// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// A run of glyphs of a UI draw list: one cell's text, as a slice of the list's glyphs and the point their
/// positions are measured from.
/// </summary>
/// <param name="X">The x the run's glyph positions are measured from: the left edge of the cell.</param>
/// <param name="Y">
/// The y they are measured from: the top edge of the cell. A glyph's own y already holds the face's ascent,
/// so a glyph lands on the baseline at <c>Y</c> plus its y, and the whole run moves by moving this point.
/// </param>
/// <param name="FirstGlyph">Where the run's glyphs start in <see cref="UiDrawList.Glyphs"/>.</param>
/// <param name="GlyphCount">How many of them there are. Never 0: a cell with nothing to draw has no run.</param>
/// <param name="PixelSize">The size the glyphs were laid out at, which the drawer looks them up by.</param>
/// <param name="Tint">The colour the glyphs are drawn in, alpha premultiplied.</param>
/// <param name="Clip">Which of <see cref="UiDrawList.Clips"/> the run is drawn under.</param>
/// <param name="Texture">
/// Which of <see cref="UiDrawList.Textures"/> the glyphs are drawn from, which is
/// <see cref="UiDrawList.GlyphPages"/>.
/// </param>
/// <param name="SortKey">
/// Which layer of the frame it is drawn in: <see cref="UiDrawList.TheScreen"/>, or
/// <see cref="UiDrawList.OverTheWholeFrame"/> for what a kind draws over the whole frame. The renderer draws
/// a pass from the lowest key to the highest, so a layer covers every quad, line and glyph run of the one
/// below it however the drawer walked them.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct DrawGlyphRun(
    int X,
    int Y,
    int FirstGlyph,
    int GlyphCount,
    int PixelSize,
    Rgba Tint,
    int Clip,
    int Texture,
    int SortKey);
