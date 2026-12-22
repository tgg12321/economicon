// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI.Tests;

/// <summary>
/// A font face whose every metric is a whole multiple of the pixel size: one glyph advances exactly one
/// pixel size, no pair kerns, and the vertical metrics are two pixel sizes of ascent and one each of descent
/// and line gap. A run of text is therefore exactly as wide as its characters are many, so a table test can
/// write a cell's text width down as a number of whole units instead of adding advances up.
/// </summary>
/// <remarks>
/// <see cref="BoxFontFace"/> is the face for tests that need glyphs of several widths and real kerning; this
/// one exists for the opposite reason, that nothing about the text should change a measurement.
/// </remarks>
internal sealed class FixedAdvanceFontFace : IFontFace
{
    /// <summary>The highest glyph the face has, which is printable ASCII mapped from <c>' '</c> on.</summary>
    public const int LastGlyph = LastAscii - FirstAscii + FirstPrintableGlyph;

    private const int FirstAscii = ' ';
    private const int LastAscii = '~';

    // Glyph 0 is the missing glyph, so the covered range starts one above it.
    private const int FirstPrintableGlyph = 1;
    private const int SpaceGlyph = FirstPrintableGlyph;

    /// <summary>Multiples of the pixel size the face's vertical metrics come to.</summary>
    private const int AscentSizes = 2;
    private const int DescentSizes = 1;
    private const int LineGapSizes = 1;

    public int MissingGlyph => 0;

    public FontMetrics Metrics(int pixelSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);

        return new FontMetrics(AscentSizes * pixelSize, DescentSizes * pixelSize, LineGapSizes * pixelSize);
    }

    public int GlyphFor(int codePoint) => codePoint is >= FirstAscii and <= LastAscii
        ? codePoint - FirstAscii + FirstPrintableGlyph
        : MissingGlyph;

    public GlyphMetrics MetricsOf(int glyph, int pixelSize)
    {
        ThrowIfNotAGlyph(glyph);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);

        // The space has nothing to draw and still advances a whole pixel size, like every other glyph. The
        // box of a glyph that draws fills its advance and its ascent, so the box is exact at every size too.
        return glyph == SpaceGlyph
            ? new GlyphMetrics(pixelSize, 0, 0, 0, 0)
            : new GlyphMetrics(pixelSize, 0, -AscentSizes * pixelSize, pixelSize, AscentSizes * pixelSize);
    }

    public int Kerning(int previousGlyph, int glyph, int pixelSize)
    {
        ThrowIfNotAGlyph(previousGlyph);
        ThrowIfNotAGlyph(glyph);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);

        return 0;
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
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The coverage buffer holds {0} bytes, and glyph {1} at size {2} needs {3} at a stride "
                    + "of {4}.",
                    coverage.Length,
                    glyph,
                    pixelSize,
                    needed,
                    stride),
                nameof(coverage));
        }

        // One coverage value per glyph, so a pixel test can tell from the bytes which glyph was drawn.
        var fill = (byte)((2 * glyph) + 1);
        for (var y = 0; y < box.Height; y++)
        {
            coverage.Slice(y * stride, box.Width).Fill(fill);
        }
    }

    private static void ThrowIfNotAGlyph(int glyph)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(glyph);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(glyph, LastGlyph);
    }
}
