// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The atlas's cache and its placement of glyphs on pages. Every number here is worked out from
/// <see cref="BoxFontFace"/>'s metrics and the padding, so a change in where the atlas puts a glyph shows up
/// as a failure and not as a test that follows the code.
/// </summary>
public class GlyphAtlasTests
{
    private const int PageSize = 64;
    private const int Padding = 1;
    private const int Size = 16;
    private const int Font = 0;

    // Three ASCII glyphs BoxFontFace gives three different boxes at size 16: 8x8, 10x10 and 8x8 again.
    private const int A = 34;
    private const int B = 35;
    private const int G = 40;

    // NUnit holds one fixture for every case in it, so each case gets a face of its own to count on.
    private CountingFontFace _face = new();

    [SetUp]
    public void ANewFaceForEachCase() => _face = new CountingFontFace();

    // Whoever keeps a map of where the atlas's glyphs sit makes it at this, so the map cannot grow while it
    // is filled (GlyphSupply). A glyph with anything to draw is at least a pixel square, so padded it takes
    // (1 + 2 * padding) squared of a page and no page holds more than its area divided by that.
    [TestCase(8, 1, 0, 64)]
    [TestCase(64, 1, 1, 455)]
    [TestCase(64, 3, 1, 1365)]
    [TestCase(64, 1, 7, 18)]
    public void GlyphsItHasRoomFor_PagesAndPadding_IsWhatThePagesHoldOfTheSmallestGlyphThereCanBe(
        int pageSize, int pageCount, int padding, int expected)
    {
        var atlas = new GlyphAtlas(pageSize, pageCount, padding);

        Assert.That(atlas.GlyphsItHasRoomFor, Is.EqualTo(expected));
    }

    [Test]
    public void TryRasterize_AGlyphNotCachedYet_PutsItOnTheFirstPageInsideThePadding()
    {
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);

        var placed = atlas.TryRasterize(Font, Size, A, _face, out var glyph);

        Assert.That(placed, Is.True);
        Assert.That(glyph, Is.EqualTo(new AtlasGlyph(Page: 0, X: Padding, Y: Padding, Width: 8, Height: 8, Left: 1, Top: -8)));
    }

    [Test]
    public void TryRasterize_ASecondGlyph_PutsItBesideTheFirstWithThePaddingBetweenThem()
    {
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        atlas.TryRasterize(Font, Size, A, _face, out var first);

        atlas.TryRasterize(Font, Size, B, _face, out var second);

        // The first glyph reserved 10 by 10 at the page's corner, so the second starts past it with one
        // pixel of padding on each side of both.
        Assert.That(first.X + first.Width + (2 * Padding), Is.EqualTo(second.X));
        Assert.That(second, Is.EqualTo(new AtlasGlyph(Page: 0, X: 11, Y: Padding, Width: 10, Height: 10, Left: 1, Top: -10)));
    }

    [Test]
    public void TryRasterize_TheSameGlyphTwice_RasterizesItOnceAndPlacesItOnce()
    {
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);

        atlas.TryRasterize(Font, Size, A, _face, out var first);
        atlas.TryRasterize(Font, Size, A, _face, out var again);

        Assert.That(again, Is.EqualTo(first));
        Assert.That(_face.Rasterized, Is.EqualTo(new[] { (A, Size) }));
    }

    [Test]
    public void TryRasterize_TwoSizesThatQuantizeToOneSize_ShareTheGlyphRasterizedOnce()
    {
        var atlas = new GlyphAtlas(pageSize: 128, pageCount: 1, Padding);
        var shared = GlyphAtlas.PixelSizeFor(65);
        Assert.That(GlyphAtlas.PixelSizeFor(66), Is.EqualTo(shared), "the two sizes do quantize together");

        atlas.TryRasterize(Font, 65, A, _face, out var asked65);
        atlas.TryRasterize(Font, 66, A, _face, out var asked66);

        Assert.That(asked66, Is.EqualTo(asked65));
        Assert.That(_face.Rasterized, Is.EqualTo(new[] { (A, shared) }));
    }

    [Test]
    public void TryRasterize_TwoSizesThatQuantizeApart_EachGetTheirOwnGlyph()
    {
        var atlas = new GlyphAtlas(pageSize: 128, pageCount: 2, Padding);
        Assert.That(
            GlyphAtlas.PixelSizeFor(64),
            Is.Not.EqualTo(GlyphAtlas.PixelSizeFor(66)),
            "the two sizes do quantize apart");

        atlas.TryRasterize(Font, 64, A, _face, out var asked64);
        atlas.TryRasterize(Font, 66, A, _face, out var asked66);

        Assert.That(asked66, Is.Not.EqualTo(asked64));
        Assert.That(_face.Rasterized, Is.EqualTo(new[] { (A, 64), (A, 66) }));
    }

    [Test]
    public void TryRasterize_OneGlyphUnderTwoFonts_KeepsThemApart()
    {
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        var second = new CountingFontFace();

        atlas.TryRasterize(Font, Size, A, _face, out var first);
        atlas.TryRasterize(Font + 1, Size, A, second, out var other);

        Assert.That(other, Is.Not.EqualTo(first));
        Assert.That(second.Rasterized, Is.EqualTo(new[] { (A, Size) }));
    }

    [Test]
    public void TryRasterize_AGlyphWithNothingToDraw_CachesAnEmptyRectangleAndRasterizesNothing()
    {
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        var space = _face.GlyphFor(' ');
        Assert.That(_face.MetricsOf(space, Size).Width, Is.Zero, "a space has nothing to draw");

        var placed = atlas.TryRasterize(Font, Size, space, _face, out var glyph);

        Assert.That(placed, Is.True);
        Assert.That(glyph, Is.EqualTo(default(AtlasGlyph)));
        Assert.That(_face.Rasterized, Is.Empty);
    }

    [Test]
    public void TryRasterize_AGlyphThatNoPageHasRoomFor_AnswersFalseAndCachesNothing()
    {
        var atlas = new GlyphAtlas(pageSize: 16, pageCount: 1, Padding);
        atlas.TryRasterize(Font, Size, A, _face, out _);

        var placed = atlas.TryRasterize(Font, Size, B, _face, out var glyph);

        Assert.That(placed, Is.False);
        Assert.That(glyph, Is.EqualTo(default(AtlasGlyph)));
        Assert.That(atlas.Statistics.GlyphsCached, Is.EqualTo(1));
    }

    [Test]
    public void TryRasterize_AGlyphTheFirstPageIsFullFor_OpensTheNextPage()
    {
        var atlas = new GlyphAtlas(pageSize: 16, pageCount: 2, Padding);
        atlas.TryRasterize(Font, Size, A, _face, out var first);

        atlas.TryRasterize(Font, Size, G, _face, out var next);

        Assert.That(first.Page, Is.Zero);
        Assert.That(next, Is.EqualTo(new AtlasGlyph(Page: 1, X: Padding, Y: Padding, Width: 8, Height: 8, Left: 1, Top: -8)));
    }

    [Test]
    public void TryFind_AGlyphNothingHasRasterized_AnswersFalse()
    {
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);

        var found = atlas.TryFind(Font, Size, A, out var glyph);

        Assert.That(found, Is.False);
        Assert.That(glyph, Is.EqualTo(default(AtlasGlyph)));
    }

    [Test]
    public void TryFind_ACachedGlyph_AnswersWhereTryRasterizePutItAndRasterizesNothingMore()
    {
        var atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        atlas.TryRasterize(Font, Size, A, _face, out var placed);

        var found = atlas.TryFind(Font, Size, A, out var glyph);

        Assert.That(found, Is.True);
        Assert.That(glyph, Is.EqualTo(placed));
        Assert.That(_face.Rasterized, Has.Count.EqualTo(1));
    }

    [Test]
    public void TryFind_ASizeThatQuantizesToACachedOne_FindsThatGlyph()
    {
        var atlas = new GlyphAtlas(pageSize: 128, pageCount: 1, Padding);
        atlas.TryRasterize(Font, 65, A, _face, out var placed);

        var found = atlas.TryFind(Font, 66, A, out var glyph);

        Assert.That(found, Is.True);
        Assert.That(glyph, Is.EqualTo(placed));
    }

    [TestCase(1, 1)]
    [TestCase(16, 16)]
    [TestCase(63, 63)]
    [TestCase(64, 64)]
    [TestCase(65, 66)]
    [TestCase(66, 66)]
    [TestCase(127, 128)]
    [TestCase(128, 128)]
    [TestCase(129, 132)]
    [TestCase(500, 504)]
    [TestCase(512, 512)]
    public void PixelSizeFor_ASizeSomeoneAsksFor_RoundsItUpToTheNextSizeTheAtlasKeeps(int wanted, int kept) =>
        Assert.That(GlyphAtlas.PixelSizeFor(wanted), Is.EqualTo(kept));

    [TestCase(1)]
    [TestCase(64)]
    [TestCase(66)]
    [TestCase(132)]
    [TestCase(512)]
    public void PixelSizeFor_ASizeItAlreadyKeeps_LeavesItAlone(int kept) =>
        Assert.That(GlyphAtlas.PixelSizeFor(kept), Is.EqualTo(kept));

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(TextLayout.LargestPixelSize + 1)]
    public void PixelSizeFor_ASizeNothingCanBeLaidOutAt_Throws(int wanted) =>
        Assert.That(() => GlyphAtlas.PixelSizeFor(wanted), Throws.InstanceOf<ArgumentOutOfRangeException>());

    [TestCase(0, 2, 1, TestName = "GlyphAtlas_APageSizeOfNothing_Throws")]
    [TestCase(64, 0, 1, TestName = "GlyphAtlas_NoPages_Throws")]
    [TestCase(64, 2, -1, TestName = "GlyphAtlas_PaddingBelowNothing_Throws")]
    [TestCase(64, 2, 32, TestName = "GlyphAtlas_PaddingNoGlyphWouldFitAround_Throws")]
    public void GlyphAtlas_SizesNoAtlasCanBeBuiltFrom_Throws(int pageSize, int pageCount, int padding) =>
        Assert.That(
            () => new GlyphAtlas(pageSize, pageCount, padding),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
}
