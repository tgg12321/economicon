// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The engine's own font reader, over the real TrueType font the repo commits (src/Economicon.Cli/fonts/syncopate,
/// Apache-2.0). Every number here is the font's own, so the assertions say what shape a glyph has rather
/// than its exact pixels: a font file's numbers are its designer's, not this engine's.
/// </summary>
internal sealed class TrueTypeFaceTests
{
    private const int PixelSize = 32;

    /// <summary>A code point a Latin display font has no glyph for (CJK "one").</summary>
    private const int ACodePointTheFontLacks = 0x4E00;

    private static IFontFace TheTestFont() => TrueTypeFonts.Read(TestFonts.Syncopate());

    [Test]
    public void Metrics_OfTheTestFont_ReportAPositiveAscentAndDescent()
    {
        var metrics = TheTestFont().Metrics(PixelSize);

        Assert.That(metrics.Ascent, Is.GreaterThan(0));
        Assert.That(metrics.Descent, Is.GreaterThan(0), "descent is positive, as FontMetrics says");
        Assert.That(metrics.LineGap, Is.GreaterThanOrEqualTo(0));
    }

    [Test]
    public void GlyphFor_ACodePointTheFontHas_IsNotTheMissingGlyph()
    {
        var face = TheTestFont();

        Assert.That(face.GlyphFor('A'), Is.Not.EqualTo(face.MissingGlyph));
    }

    [Test]
    public void GlyphFor_ACodePointTheFontLacks_IsTheMissingGlyph()
    {
        var face = TheTestFont();

        Assert.That(face.GlyphFor(ACodePointTheFontLacks), Is.EqualTo(face.MissingGlyph));
    }

    [Test]
    public void MetricsOf_AGlyphWithCoverage_AdvancesAndSitsAboveTheBaseline()
    {
        var face = TheTestFont();

        var box = face.MetricsOf(face.GlyphFor('A'), PixelSize);

        Assert.That(box.Advance, Is.GreaterThan(0));
        Assert.That(box.Width, Is.GreaterThan(0));
        Assert.That(box.Height, Is.GreaterThan(0));
        Assert.That(box.Top, Is.LessThan(0), "a capital A stands above the baseline");
    }

    [Test]
    public void MetricsOf_AGlyphAtTwoSizes_IsLargerAtTheLargerSize()
    {
        var face = TheTestFont();
        var glyph = face.GlyphFor('A');

        var small = face.MetricsOf(glyph, PixelSize);
        var large = face.MetricsOf(glyph, PixelSize * 2);

        Assert.That(large.Advance, Is.GreaterThan(small.Advance));
        Assert.That(large.Height, Is.GreaterThan(small.Height));
    }

    [Test]
    public void Rasterize_AGlyphWithCoverage_FillsPixelsAndWritesNothingPastTheGlyph()
    {
        var face = TheTestFont();
        var glyph = face.GlyphFor('A');
        var box = face.MetricsOf(glyph, PixelSize);
        var stride = box.Width + 3;
        var coverage = new byte[(box.Height + 2) * stride];
        var lastPixel = ((box.Height - 1) * stride) + box.Width;

        face.Rasterize(glyph, PixelSize, coverage, stride);

        Assert.That(coverage[..lastPixel], Has.Some.GreaterThan(0), "a capital A has coverage to draw");
        Assert.That(coverage[lastPixel..], Has.All.Zero, "nothing is written past the glyph's last pixel");
    }

    [Test]
    public void Rasterize_AGlyphWithNothingToDraw_WritesNothing()
    {
        var face = TheTestFont();
        var glyph = face.GlyphFor(' ');
        var coverage = new byte[16];

        face.Rasterize(glyph, PixelSize, coverage, stride: 4);

        Assert.That(coverage, Has.All.Zero);
        Assert.That(face.MetricsOf(glyph, PixelSize).Width, Is.Zero, "a space covers no pixels");
    }

    [Test]
    public void Kerning_APairTheFontKerns_PullsTheGlyphsTogether()
    {
        var face = TheTestFont();

        var kerning = face.Kerning(face.GlyphFor('A'), face.GlyphFor('T'), PixelSize);

        Assert.That(kerning, Is.LessThan(0), "the test font sets A before T closer together");
    }

    [Test]
    public void Kerning_APairTheFontLeavesAlone_IsZero()
    {
        var face = TheTestFont();

        var kerning = face.Kerning(face.GlyphFor('H'), face.GlyphFor('H'), PixelSize);

        Assert.That(kerning, Is.Zero);
    }

    [Test]
    public void Of_TwoGlyphsTheFontKerns_PutsTheSecondInsideTheFirstsAdvance()
    {
        var face = TheTestFont();
        var glyphs = new LaidOutGlyph[2];

        var laidOut = TextLayout.Of("AT", face, PixelSize, wrapWidth: int.MaxValue, glyphs);

        Assert.That(laidOut.GlyphCount, Is.EqualTo(2));
        var unkerned = face.MetricsOf(glyphs[0].Glyph, PixelSize).Advance;
        Assert.That(glyphs[1].X, Is.LessThan(unkerned).And.GreaterThan(0));
    }

    // The shape a damaged outline table takes that the fuzz run found (progress.md, T7): a box the wrong way
    // round would otherwise reach the atlas as a negative width and a buffer length that cannot be made.
    [Test]
    public void MetricsOf_AGlyphWhoseOutlineBoxIsInsideOut_ReportsNothingToDraw()
    {
        var face = TrueTypeFonts.Read(CorruptedFonts.WithEveryGlyphBoxInsideOut(TestFonts.Syncopate()));
        var glyph = face.GlyphFor('A');

        var box = face.MetricsOf(glyph, PixelSize);

        Assert.That(box.Width, Is.Zero);
        Assert.That(box.Height, Is.Zero);
        Assert.That(box.Advance, Is.GreaterThan(0), "the glyph still moves the pen");
    }

    [Test]
    public void Rasterize_AGlyphWhoseOutlineBoxIsInsideOut_WritesNothing()
    {
        var face = TrueTypeFonts.Read(CorruptedFonts.WithEveryGlyphBoxInsideOut(TestFonts.Syncopate()));
        var coverage = new byte[64];

        face.Rasterize(face.GlyphFor('A'), PixelSize, coverage, stride: 8);

        Assert.That(coverage, Is.All.Zero);
    }
    // A damaged glyph count leaves the font's own table of code points pointing at glyphs the count says are
    // not there, which the fuzz run reached (progress.md, T7): the engine owes the caller a refusal of the
    // file, not an argument error about an id the engine itself produced.
    [Test]
    public void GlyphFor_AFontWhoseCodePointsPointPastItsGlyphCount_SaysTheFontIsUnreadable()
    {
        var face = TrueTypeFonts.Read(CorruptedFonts.WithGlyphCountChanged(TestFonts.Syncopate(), 9));

        Assert.That(() => face.GlyphFor('A'), Throws.InstanceOf<InvalidDataException>());
    }
}
