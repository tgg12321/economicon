// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// What a run of text came to: its size, its lines, and how much of the caller's glyph buffer it filled.
/// The glyphs themselves are the first <paramref name="GlyphCount"/> entries of that buffer.
/// </summary>
/// <param name="PixelSize">The pixel size the text was laid out at.</param>
/// <param name="Width">
/// The widest line's width: the pen after that line's last glyph that was not a space, so spaces at the end
/// of a line add nothing. It can pass the wrapping width only where one glyph on its own is wider than it.
/// </param>
/// <param name="Height"><paramref name="Lines"/> times the line height, 0 for the empty string.</param>
/// <param name="Lines">The lines the text took, 0 for the empty string.</param>
/// <param name="GlyphCount">
/// The glyphs written to the caller's buffer. Only glyphs with coverage to draw are written, so a space is
/// not one of them.
/// </param>
/// <param name="MissingGlyphCount">
/// How many code points came to the face's missing glyph, because the face has no glyph for them or because
/// they were a lone surrogate.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct LaidOutText(
    int PixelSize, int Width, int Height, int Lines, int GlyphCount, int MissingGlyphCount);
