// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// Where one glyph's coverage sits in the atlas: the rectangle holds the glyph's own pixels, and the padding
/// the atlas keeps around it is outside the rectangle. A glyph with nothing to draw takes no room and comes
/// back as the default, every field zero.
/// </summary>
/// <param name="Page">The page the glyph is on, from 0.</param>
/// <param name="X">The rectangle's left edge on the page.</param>
/// <param name="Y">The rectangle's top edge on the page.</param>
/// <param name="Width">The rectangle's width, the glyph's own.</param>
/// <param name="Height">The rectangle's height, the glyph's own.</param>
/// <param name="Left">How far right of the pen the glyph's left edge is drawn.</param>
/// <param name="Top">How far below the baseline the glyph's top edge is drawn, negative above it.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct AtlasGlyph(int Page, int X, int Y, int Width, int Height, int Left, int Top);
