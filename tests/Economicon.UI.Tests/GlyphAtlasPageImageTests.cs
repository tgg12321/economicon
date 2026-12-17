// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Tests;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A page written out as a picture, so an agent can open it and see which letters the atlas is holding and
/// how they are laid out. Written off the frame thread, because an image of a whole page is far too much work
/// to do inside a frame (design section 4.2).
/// </summary>
public class GlyphAtlasPageImageTests
{
    private const int PageSize = 64;
    private const int Padding = 1;
    private const int Size = 16;
    private const int Font = 0;
    private const int A = 34;
    private const int B = 35;

    private readonly BoxFontFace _face = new();

    [Test]
    public void WritePage_APageOfGlyphs_HoldsEveryGlyphsCoverageAtItsRectangle()
    {
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        atlas.TryRasterize(Font, Size, A, _face, out var first);
        atlas.TryRasterize(Font, Size, B, _face, out var second);

        var page = WrittenOnAThreadOfItsOwn(atlas, page: 0);

        Assert.That(page.Width, Is.EqualTo(PageSize));
        Assert.That(page.Height, Is.EqualTo(PageSize));
        AssertHoldsGlyph(page, first, A);
        AssertHoldsGlyph(page, second, B);
    }

    [Test]
    public void WritePage_APageOfGlyphs_LeavesThePaddingAroundEachOfThemClear()
    {
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        atlas.TryRasterize(Font, Size, A, _face, out var glyph);

        var page = WrittenOnAThreadOfItsOwn(atlas, page: 0);

        // The row above the glyph and the column left of it are the padding, and the glyph's own first row
        // is its box's edge, so a glyph written one pixel out would fail this.
        Assert.That(CoverageAt(page, glyph.X, glyph.Y - Padding), Is.Zero);
        Assert.That(CoverageAt(page, glyph.X - Padding, glyph.Y), Is.Zero);
        Assert.That(CoverageAt(page, glyph.X, glyph.Y), Is.EqualTo(BoxFontFace.Edge));
    }

    [Test]
    public void WritePage_APageNothingHasBeenPutOn_HoldsAPageOfNoCoverage()
    {
        var atlas = new GlyphAtlas(PageSize, pageCount: 2, Padding);
        atlas.TryRasterize(Font, Size, A, _face, out _);

        var page = WrittenOnAThreadOfItsOwn(atlas, page: 1);

        Assert.That(page.Pixels, Is.All.Zero);
    }

    [TestCase(-1)]
    [TestCase(2)]
    public void WritePage_APageTheAtlasDoesNotHave_Throws(int page)
    {
        var atlas = new GlyphAtlas(PageSize, pageCount: 2, Padding);
        using var stream = new MemoryStream();

        Assert.That(
            () => atlas.WritePage(page, stream),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void WritePage_ToNoStream_Throws() =>
        Assert.That(
            () => new GlyphAtlas(PageSize, pageCount: 1, Padding).WritePage(0, null!),
            Throws.ArgumentNullException);

    private static PngFile WrittenOnAThreadOfItsOwn(GlyphAtlas atlas, int page)
    {
        using var stream = new MemoryStream();
        var writing = new ThreadOfItsOwn(() => atlas.WritePage(page, stream));

        writing.Join();

        Assert.That(writing.Id, Is.Not.EqualTo(Environment.CurrentManagedThreadId));
        return PngFile.Read(stream.ToArray());
    }

    private void AssertHoldsGlyph(PngFile page, AtlasGlyph placed, int glyph)
    {
        var coverage = new byte[placed.Width * placed.Height];
        _face.Rasterize(glyph, Size, coverage, placed.Width);

        var written = new byte[coverage.Length];
        for (var y = 0; y < placed.Height; y++)
        {
            for (var x = 0; x < placed.Width; x++)
            {
                written[(y * placed.Width) + x] = CoverageAt(page, placed.X + x, placed.Y + y);
            }
        }

        Assert.That(written, Is.EqualTo(coverage));
        Assert.That(coverage, Has.Some.GreaterThan(0), "the glyph has ink to find");
    }

    /// <summary>
    /// The coverage one pixel of the written page holds. The writer gives every channel the coverage, so a
    /// page opens as a grey picture of the glyphs; reading one channel back reads the coverage.
    /// </summary>
    private static byte CoverageAt(PngFile page, int x, int y)
    {
        var pixel = ((y * page.Width) + x) * 3;
        Assert.That(
            page.Pixels[pixel..(pixel + 3)],
            Is.All.EqualTo(page.Pixels[pixel]),
            "coverage is written to every channel");
        return page.Pixels[pixel];
    }
}
