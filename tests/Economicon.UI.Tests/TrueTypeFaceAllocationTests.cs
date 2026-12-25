// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a face costs the frame thread. Layout asks a face for a glyph's metrics and kerning for every
/// character on screen, so the tables behind those answers are made with the face, on the thread that read
/// the font, and never while a frame is measured: a font read while the frames draw - the refilling text
/// scene's second font - is laid out for the first time inside a measured frame
/// (work/m4-frame-bench/goal.md, <i>Loading and refill remain inside the measured proof</i>). The fixture
/// runs on its own, because an exact byte count needs a worker NUnit is not running other fixtures on.
/// </summary>
[NonParallelizable]
internal sealed class TrueTypeFaceAllocationTests
{
    // Every whole size below 64 is one of its own (GlyphAtlas.PixelSizeFor), so each run below asks at a
    // size the face has never answered at, which is what a font arriving mid-run does on its first frame.
    private const int FirstSize = 17;

    // Allocation.Measure runs the code once for each warm-up run and once for each measured run.
    private const int WarmUpRuns = 1;
    private const int MeasuredRuns = 32;
    private const int AGlyphTheFontHas = 2;

    // Code points far enough apart that every run falls in a block of its own, starting past the letters
    // this font has: a run that answered from the block the run before it filled would prove nothing.
    private const int FirstCodePoint = 0x0400;
    private const int CodePointsApart = 0x0100;

    /// <summary>
    /// The bug this catches: the tables for a pixel size were made the first time text was laid out at it,
    /// which for a font that arrives while frames draw is a measured frame - 76,000 bytes on the frame
    /// thread of <c>presentation-acceptance:text-load-refill</c>.
    /// </summary>
    [Test]
    public void MetricsOf_AGlyphAtASizeTheFaceNeverAnsweredAtBefore_AllocatesNothing()
    {
        var face = TrueTypeFonts.Read(TestFonts.Syncopate());

        var bytes = Allocation.Measure(WarmUpRuns, MeasuredRuns, run =>
            face.MetricsOf(AGlyphTheFontHas, FirstSize + run));

        Assert.That(bytes, Is.Zero);
    }

    [Test]
    public void Kerning_APairAtASizeTheFaceNeverAnsweredAtBefore_AllocatesNothing()
    {
        var face = TrueTypeFonts.Read(TestFonts.Syncopate());

        var bytes = Allocation.Measure(WarmUpRuns, MeasuredRuns, run =>
            face.Kerning(AGlyphTheFontHas, AGlyphTheFontHas + 1, FirstSize + run));

        Assert.That(bytes, Is.Zero);
    }

    /// <summary>
    /// The other half of the same bug: which glyph a code point maps to was remembered in blocks made the
    /// first time a code point of that block was laid out - the last 1,048 bytes on the frame thread of
    /// <c>presentation-acceptance:text-load-refill</c>, where the second font maps its first letters inside
    /// a measured frame.
    /// </summary>
    [Test]
    public void GlyphFor_CodePointsTheFaceWasNeverAskedAboutBefore_AllocateNothing()
    {
        var face = TrueTypeFonts.Read(TestFonts.Syncopate());

        var bytes = Allocation.Measure(WarmUpRuns, MeasuredRuns, run =>
            face.GlyphFor(FirstCodePoint + (run * CodePointsApart)));

        Assert.That(bytes, Is.Zero);
    }

    // Letters the font has, and code points far from them that it has not: both are answers a face keeps.
    [TestCase('A')]
    [TestCase(FirstCodePoint)]
    public void GlyphFor_TheSameCodePointTwice_AnswersTheSameGlyph(int codePoint)
    {
        var face = TrueTypeFonts.Read(TestFonts.Syncopate());

        var first = face.GlyphFor(codePoint);

        Assert.That(face.GlyphFor(codePoint), Is.EqualTo(first));
    }

    // A face keeps its answers at a few sizes and reads the file again past them, so the answers have to be
    // the same either way: a size the tables hold and a size far past what any of them hold.
    [TestCase(FirstSize)]
    [TestCase(FirstSize + MeasuredRuns)]
    public void MetricsOf_TheSameGlyphAtTheSameSizeTwice_AnswersTheSameBox(int pixelSize)
    {
        var face = TrueTypeFonts.Read(TestFonts.Syncopate());
        var glyph = face.GlyphFor('A');

        var first = face.MetricsOf(glyph, pixelSize);
        var again = face.MetricsOf(glyph, pixelSize);

        Assert.That(again, Is.EqualTo(first));
        Assert.That(first.Width, Is.GreaterThan(0), "a letter has pixels");
    }
}
