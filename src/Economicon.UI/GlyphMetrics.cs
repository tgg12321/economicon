// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// One glyph's metrics at one pixel size, in whole pixels. The bounds are where the glyph's coverage bitmap
/// sits relative to the pen: the pen is on the baseline at the glyph's origin, x grows right and y grows
/// down, so <paramref name="Top"/> is negative for the part of a glyph above the baseline.
/// </summary>
/// <param name="Advance">How far the pen moves right after this glyph.</param>
/// <param name="Left">The coverage bitmap's left edge, from the pen.</param>
/// <param name="Top">The coverage bitmap's top edge, from the baseline.</param>
/// <param name="Width">The coverage bitmap's width; 0 for a glyph with nothing to draw.</param>
/// <param name="Height">The coverage bitmap's height; 0 for a glyph with nothing to draw.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct GlyphMetrics(int Advance, int Left, int Top, int Width, int Height);
