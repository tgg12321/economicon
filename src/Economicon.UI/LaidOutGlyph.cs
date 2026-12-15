// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// One glyph where layout put it. <paramref name="X"/> and <paramref name="Y"/> are the pen: x grows right
/// from the left edge of the laid-out text, y grows down from its top edge, and y is on the glyph's baseline,
/// so the glyph's coverage sits at <c>X + Left</c>, <c>Y + Top</c> of its
/// <see cref="GlyphMetrics"/>. Both are whole pixels.
/// </summary>
/// <param name="Glyph">The glyph, from <see cref="IFontFace.GlyphFor"/>.</param>
/// <param name="X">The pen's x, at the glyph's origin.</param>
/// <param name="Y">The baseline's y.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct LaidOutGlyph(int Glyph, int X, int Y);
