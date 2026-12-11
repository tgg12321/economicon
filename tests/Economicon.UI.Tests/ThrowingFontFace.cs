// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>
/// A face that cannot rasterize: whatever it is asked for, it throws. A broken face is a face's own bug, and
/// what matters to the engine is where its exception lands - on the thread that rasterizes, never on a frame.
/// </summary>
internal sealed class ThrowingFontFace : IFontFace
{
    /// <summary>What the face throws, so a test can tell it from any other failure.</summary>
    internal const string Reason = "This face cannot rasterize anything.";

    private readonly BoxFontFace _face = new();

    public int MissingGlyph => _face.MissingGlyph;

    public FontMetrics Metrics(int pixelSize) => _face.Metrics(pixelSize);

    public int GlyphFor(int codePoint) => _face.GlyphFor(codePoint);

    public GlyphMetrics MetricsOf(int glyph, int pixelSize) => _face.MetricsOf(glyph, pixelSize);

    public int Kerning(int previousGlyph, int glyph, int pixelSize) =>
        _face.Kerning(previousGlyph, glyph, pixelSize);

    public void Rasterize(int glyph, int pixelSize, Span<byte> coverage, int stride) =>
        throw new InvalidOperationException(Reason);
}
