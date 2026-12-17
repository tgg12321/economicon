// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>
/// A font face with no font file behind it: every metric, bound, kerning pair and coverage byte is integer
/// arithmetic on the glyph and the pixel size, so layout and pixel tests can state exact numbers. Its glyphs
/// are patterned boxes - an outline of full coverage around an interior the glyph alone produces - so no two
/// glyphs rasterize the same bytes and a test can tell from the pixels which glyph was drawn.
/// </summary>
/// <param name="narrowestWidthSixths">
/// How many sixths of the pixel size the narrowest box is wide, which is the one number a box font differs
/// from another one by: two faces built with different numbers advance differently, so a test can tell from
/// a laid-out width which of two fonts was used (<see cref="BoxFontFile"/>).
/// </param>
internal sealed class BoxFontFace(int narrowestWidthSixths = BoxFontFace.NarrowestWidthSixths) : IFontFace
{
    /// <summary>The narrowest box of the face a test builds when it does not care how wide the boxes are.</summary>
    public const int NarrowestWidthSixths = 2;

    /// <summary>Full coverage, on the edge of every box.</summary>
    public const byte Edge = 255;

    private const int FirstAscii = ' ';
    private const int LastAscii = '~';

    // A second covered range above the BMP, so a surrogate pair has a glyph to land on.
    private const int FirstAboveBmp = 0x1F600;
    private const int LastAboveBmp = 0x1F60F;
    private const int FirstGlyphAboveBmp = LastAscii - FirstAscii + 2;

    private const int LastGlyph = FirstGlyphAboveBmp + LastAboveBmp - FirstAboveBmp;
    private const int SpaceGlyph = 1;

    /// <summary>Every box starts one pixel right of the pen, so a left side bearing is never zero.</summary>
    private const int LeftSideBearing = 1;

    public int MissingGlyph => 0;

    public FontMetrics Metrics(int pixelSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);

        return new FontMetrics(pixelSize * 3 / 4, pixelSize / 4, pixelSize / 8);
    }

    public int GlyphFor(int codePoint) => codePoint switch
    {
        >= FirstAscii and <= LastAscii => codePoint - FirstAscii + SpaceGlyph,
        >= FirstAboveBmp and <= LastAboveBmp => codePoint - FirstAboveBmp + FirstGlyphAboveBmp,
        _ => MissingGlyph,
    };

    public GlyphMetrics MetricsOf(int glyph, int pixelSize)
    {
        ThrowIfNotAGlyph(glyph);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);

        if (glyph == SpaceGlyph)
        {
            return new GlyphMetrics(pixelSize / 2, 0, 0, 0, 0);
        }

        // Three widths and two heights over the glyphs, so a line of text has boxes of several sizes in it.
        var width = pixelSize * (narrowestWidthSixths + (glyph % 3)) / 6;
        var height = pixelSize * (3 + (glyph % 2)) / 6;
        return new GlyphMetrics(width + LeftSideBearing + 1, LeftSideBearing, -height, width, height);
    }

    public int Kerning(int previousGlyph, int glyph, int pixelSize)
    {
        ThrowIfNotAGlyph(previousGlyph);
        ThrowIfNotAGlyph(glyph);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);

        if (previousGlyph == GlyphFor('A') && (glyph == GlyphFor('V') || glyph == GlyphFor('T')))
        {
            return -(pixelSize / 8);
        }

        return previousGlyph == GlyphFor('o') && glyph == GlyphFor('o') ? pixelSize / 16 : 0;
    }

    public void Rasterize(int glyph, int pixelSize, Span<byte> coverage, int stride)
    {
        var box = MetricsOf(glyph, pixelSize);
        if (box.Width == 0 || box.Height == 0)
        {
            return;
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(stride, box.Width);
        var needed = ((box.Height - 1) * stride) + box.Width;
        if (coverage.Length < needed)
        {
            throw new ArgumentException(
                $"The coverage buffer holds {coverage.Length} bytes, and glyph {glyph} at size {pixelSize} "
                + $"needs {needed} at a stride of {stride}.",
                nameof(coverage));
        }

        var inside = (byte)((2 * glyph) + 1);
        for (var y = 0; y < box.Height; y++)
        {
            var row = coverage.Slice(y * stride, box.Width);
            row.Fill(y == 0 || y == box.Height - 1 ? Edge : inside);
            row[0] = Edge;
            row[^1] = Edge;
        }
    }

    private static void ThrowIfNotAGlyph(int glyph)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(glyph);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(glyph, LastGlyph);
    }
}
