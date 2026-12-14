// SPDX-License-Identifier: AGPL-3.0-only

using FontStashSharp.Interfaces;

namespace Economicon.UI;

/// <summary>
/// A face over one TrueType file, read by StbTrueTypeNext. The reader is pure managed and holds nothing but
/// the file's bytes, so a face that is dropped needs no closing.
/// </summary>
internal sealed class TrueTypeFace : IFontFace
{
    /// <summary>
    /// Glyph 0 is <c>.notdef</c> in every TrueType font: the glyph the format reserves for a code point the
    /// font has nothing of its own for.
    /// </summary>
    internal const int NotDefined = 0;

    private readonly IFontSource _source;
    private readonly int _glyphs;

    /// <summary>
    /// What the file has already answered. The reader reads the file's tables on every call, which a frame
    /// laying out 20,000 characters cannot afford: the three calls below cost 4.8 of the scene's 5.8 ms
    /// before this cache, and the answers never change (work/m4-text/progress.md, T10).
    /// </summary>
    private readonly GlyphMeasurements _measured;

    /// <summary>
    /// Where a glyph is rasterized before its rows are copied to the caller's span: the rasterizer writes
    /// into an array, and the caller may hand us a span of anything. Reused because one face rasterizes
    /// glyph after glyph while a font loads; a face is never used from two threads at once (see
    /// <see cref="IFontFace"/>).
    /// </summary>
    private byte[] _pixels = [];

    internal TrueTypeFace(IFontSource source, int glyphs)
    {
        _source = source;
        _glyphs = glyphs;
        _measured = new GlyphMeasurements(glyphs);
    }

    public int MissingGlyph => NotDefined;

    public FontMetrics Metrics(int pixelSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);

        int ascent, descent, lineHeight;
        try
        {
            _source.GetMetricsForSize(pixelSize, out ascent, out descent, out lineHeight);
        }
        catch (IndexOutOfRangeException reader)
        {
            throw Unreadable("vertical metrics", reader);
        }

        // The reader reports descent below the baseline as negative, FontMetrics as positive.
        return new FontMetrics(ascent, -descent, lineHeight - (ascent - descent));
    }

    public int GlyphFor(int codePoint)
    {
        if (_measured.TryGlyphFor(codePoint, out var remembered))
        {
            return remembered;
        }

        int glyph;
        try
        {
            glyph = _source.GetGlyphId(codePoint) ?? MissingGlyph;
        }
        catch (IndexOutOfRangeException reader)
        {
            throw Unreadable("the table of code points", reader);
        }

        // A font's table of code points and its glyph count come from two different tables, and a damaged
        // file can leave them disagreeing. Every id this face hands out has to be one it will measure, so a
        // file whose own numbers do not agree is refused here rather than crashing a caller that trusted it.
        if (glyph < 0 || glyph >= _glyphs)
        {
            throw new InvalidDataException(
                $"this font maps a code point to glyph {glyph}, past the {_glyphs} glyphs it says it holds.");
        }

        _measured.RememberGlyphFor(codePoint, glyph);
        return glyph;
    }

    public GlyphMetrics MetricsOf(int glyph, int pixelSize)
    {
        ThrowIfNoSuchGlyph(glyph);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);
        if (_measured.TryMetricsOf(glyph, pixelSize, out var remembered))
        {
            return remembered;
        }

        int advance, left, top, right, bottom;
        try
        {
            _source.GetGlyphMetrics(glyph, pixelSize, out advance, out left, out top, out right, out bottom);
        }
        catch (IndexOutOfRangeException reader)
        {
            throw Unreadable($"glyph {glyph}", reader);
        }

        // A damaged outline reports a box with a side of no width at all, or one the wrong way round
        // (right before left, which the fuzz run found: progress.md, T7). GlyphMetrics says a size of 0 is
        // a glyph with nothing to draw, so both come back as that: nothing above here is handed half a box
        // or a negative width to make a buffer from.
        var width = right - left;
        var height = bottom - top;
        var box = width <= 0 || height <= 0
            ? new GlyphMetrics(advance, left, top, 0, 0)
            : new GlyphMetrics(advance, left, top, width, height);

        _measured.RememberMetricsOf(glyph, pixelSize, box);
        return box;
    }

    public int Kerning(int previousGlyph, int glyph, int pixelSize)
    {
        ThrowIfNoSuchGlyph(previousGlyph);
        ThrowIfNoSuchGlyph(glyph);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);
        if (_measured.TryKerning(previousGlyph, glyph, pixelSize, out var remembered))
        {
            return remembered;
        }

        int kerning;
        try
        {
            kerning = _source.GetGlyphKernAdvance(previousGlyph, glyph, pixelSize);
        }
        catch (IndexOutOfRangeException reader)
        {
            throw Unreadable($"the kerning of glyphs {previousGlyph} and {glyph}", reader);
        }

        _measured.RememberKerning(previousGlyph, glyph, pixelSize, kerning);
        return kerning;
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
                $"glyph {glyph} at size {pixelSize} needs {needed} bytes at stride {stride}; " +
                $"the span holds {coverage.Length}.",
                nameof(coverage));
        }

        var area = box.Width * box.Height;
        if (_pixels.Length < area)
        {
            _pixels = new byte[area];
        }

        var glyphPixels = _pixels.AsSpan(0, area);
        glyphPixels.Clear();
        try
        {
            _source.RasterizeGlyphBitmap(glyph, pixelSize, _pixels, 0, box.Width);
        }
        catch (IndexOutOfRangeException reader)
        {
            throw Unreadable($"the outline of glyph {glyph}", reader);
        }

        for (var row = 0; row < box.Height; row++)
        {
            glyphPixels.Slice(row * box.Width, box.Width).CopyTo(coverage[(row * stride)..]);
        }
    }

    private void ThrowIfNoSuchGlyph(int glyph)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(glyph);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(glyph, _glyphs);
    }

    /// <summary>
    /// A font file is untrusted input, and this reader reads it lazily: a file whose tables point outside it
    /// reads past its own bytes, which the pure-managed reader turns into an index that is out of range.
    /// Says which read failed, so the pack and font around it can be named where it is caught.
    /// </summary>
    private static InvalidDataException Unreadable(string read, IndexOutOfRangeException reader) =>
        new($"this font reads past its own bytes, looking for {read}.", reader);
}
