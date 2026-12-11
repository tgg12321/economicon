// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>
/// A <see cref="BoxFontFace"/> that counts what it was asked to rasterize, so a test can show the atlas asks
/// once for a glyph it has cached and asks again only for one it has not.
/// </summary>
internal sealed class CountingFontFace : IFontFace
{
    private readonly BoxFontFace _face = new();
    private readonly List<(int Glyph, int PixelSize)> _rasterized = [];

    public int MissingGlyph => _face.MissingGlyph;

    /// <summary>Every glyph and size the atlas asked for, in the order it asked.</summary>
    public IReadOnlyList<(int Glyph, int PixelSize)> Rasterized => _rasterized;

    public FontMetrics Metrics(int pixelSize) => _face.Metrics(pixelSize);

    public int GlyphFor(int codePoint) => _face.GlyphFor(codePoint);

    public GlyphMetrics MetricsOf(int glyph, int pixelSize) => _face.MetricsOf(glyph, pixelSize);

    public int Kerning(int previousGlyph, int glyph, int pixelSize) =>
        _face.Kerning(previousGlyph, glyph, pixelSize);

    public void Rasterize(int glyph, int pixelSize, Span<byte> coverage, int stride)
    {
        _rasterized.Add((glyph, pixelSize));
        _face.Rasterize(glyph, pixelSize, coverage, stride);
    }
}
