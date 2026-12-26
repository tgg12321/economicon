// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace Economicon.DrivenHost;

/// <summary>
/// A font face whose every metric is a whole multiple of the pixel size: one glyph advances exactly one
/// pixel size, no pair kerns, and the vertical metrics are two pixel sizes of ascent and one each of descent
/// and line gap. A program lays a screen out in this face where what the screen says does not matter: the
/// <c>table-load</c> scenario, so that what its frames cost is the table's own work and not a real face's
/// metrics, and the host check's screen, which loads no font pack of its own.
/// </summary>
/// <remarks>
/// It rasterizes nothing. A layout asks a face for metrics alone - the widths it fits text into and the
/// baseline a cell's glyphs sit on - so a screen that draws no glyph never asks for a bitmap, and the one
/// this face could make would be code no pass runs. The UI tests have a face of this shape of their own; a
/// source project cannot reference a test one. It is compiled into each program that needs it rather than
/// shared as an assembly, as the rest of this folder is (src/DrivenHost/DrivenTicks.cs says why).
/// </remarks>
internal sealed class FixedAdvanceFace : IFontFace
{
    /// <summary>The highest glyph the face has, which is printable ASCII mapped from <c>' '</c> on.</summary>
    internal const int LastGlyph = LastAscii - FirstAscii + FirstPrintableGlyph;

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

    /// <summary>Refuses: this face is for measuring a table, which draws no glyph of its own.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Rasterize(int glyph, int pixelSize, Span<byte> coverage, int stride) =>
        throw new NotSupportedException(
            "The fixed-advance face of the table scenarios rasterizes nothing: a table asks a face for "
            + "metrics alone.");

    private static void ThrowIfNotAGlyph(int glyph)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(glyph);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(glyph, LastGlyph);
    }
}
