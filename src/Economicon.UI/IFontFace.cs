// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// A font face that reports metrics and rasterizes glyphs at a pixel size. The size is given on every call,
/// so one face serves every size of its font at once and holds no state that depends on a size.
/// </summary>
/// <remarks>
/// A face may be called from any thread, and that thread need not be the one the frame runs on: rasterizing a
/// glyph is heavy one-off work and belongs off the frame thread (design section 4.2). One face may not be
/// called from two threads at the same time; the caller serializes calls on a face, as FreeType asks for an
/// <c>FT_Face</c>. Two faces may be used on two threads at once.
/// </remarks>
public interface IFontFace
{
    /// <summary>The glyph this face draws for a code point it has no glyph of its own for.</summary>
    public int MissingGlyph { get; }

    /// <summary>The face's vertical metrics at <paramref name="pixelSize"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pixelSize"/> is not positive.</exception>
    public FontMetrics Metrics(int pixelSize);

    /// <summary>
    /// The glyph for <paramref name="codePoint"/>, or <see cref="MissingGlyph"/> if the face has none.
    /// </summary>
    public int GlyphFor(int codePoint);

    /// <summary>One glyph's metrics at <paramref name="pixelSize"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="pixelSize"/> is not positive, or the face has no such glyph.
    /// </exception>
    public GlyphMetrics MetricsOf(int glyph, int pixelSize);

    /// <summary>
    /// How much to add to the pen between two glyphs the face kerns, 0 where it kerns nothing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="pixelSize"/> is not positive, or the face has no such glyph.
    /// </exception>
    public int Kerning(int previousGlyph, int glyph, int pixelSize);

    /// <summary>
    /// Writes one glyph's 8-bit coverage into <paramref name="coverage"/>, which the caller owns: row
    /// <c>y</c> of the glyph starts at <c>y * stride</c>, 0 is no coverage and 255 is full coverage. The
    /// glyph's rows and columns are <see cref="MetricsOf"/>'s <c>Height</c> and <c>Width</c>; a glyph with
    /// nothing to draw writes nothing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="pixelSize"/> is not positive, the face has no such glyph, or
    /// <paramref name="stride"/> is narrower than the glyph.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="coverage"/> is too small for the glyph.</exception>
    public void Rasterize(int glyph, int pixelSize, Span<byte> coverage, int stride);
}
