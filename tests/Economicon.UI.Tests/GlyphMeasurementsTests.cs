// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a font file answered, kept so the next frame does not read the file again. The cache is allowed to
/// forget (the caller then reads the file), so every case here checks the one thing that would be a bug: an
/// answer that is not what was remembered for that glyph, pair, size or code point.
/// </summary>
internal sealed class GlyphMeasurementsTests
{
    private const int Glyphs = 1_000;
    private const int PixelSize = 16;
    private const int AnotherPixelSize = 24;

    /// <summary>More pairs than one font's text uses, to run the table past the slots it starts with.</summary>
    private const int ManyPairs = 4_000;

    /// <summary>More sizes than a game's UI has, to run the cache past the sizes it starts with.</summary>
    private const int ManySizes = 40;

    /// <summary>Spread over this many glyphs each way, so all of the pairs are different pairs.</summary>
    private const int GlyphsPairedWith = 100;

    /// <summary>More code points than the table a face is made with holds at once.</summary>
    private const int ManyCodePoints = 20_000;

    private static readonly GlyphMetrics ABox = new(Advance: 9, Left: 1, Top: -11, Width: 7, Height: 10);

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(Glyphs - 1)]
    public void TryMetricsOf_AGlyphItWasGiven_AnswersThatGlyphsBox(int glyph)
    {
        var measurements = new GlyphMeasurements(Glyphs);
        measurements.RememberMetricsOf(glyph, PixelSize, ABox);

        Assert.That(measurements.TryMetricsOf(glyph, PixelSize, out var box), Is.True);
        Assert.That(box, Is.EqualTo(ABox));
    }

    [Test]
    public void TryMetricsOf_AGlyphItWasNeverGiven_AnswersNothing()
    {
        var measurements = new GlyphMeasurements(Glyphs);
        measurements.RememberMetricsOf(glyph: 7, PixelSize, ABox);

        Assert.That(measurements.TryMetricsOf(glyph: 8, PixelSize, out _), Is.False);
    }

    [Test]
    public void TryMetricsOf_TheSameGlyphAtAnotherSize_AnswersNothing()
    {
        var measurements = new GlyphMeasurements(Glyphs);
        measurements.RememberMetricsOf(glyph: 7, PixelSize, ABox);

        Assert.That(measurements.TryMetricsOf(glyph: 7, AnotherPixelSize, out _), Is.False);
    }

    [Test]
    public void TryMetricsOf_GlyphsRememberedAtManySizes_AnswersEachSizesOwnBox()
    {
        var measurements = new GlyphMeasurements(Glyphs);
        RememberABoxAtEverySize(measurements);

        Assert.That(SizesAnsweredWithAnotherSizesBox(measurements), Is.Zero);
    }

    [TestCase(0)]
    [TestCase(-3)]
    [TestCase(7)]
    public void TryKerning_APairItWasGiven_AnswersThatPairsKerning(int kerning)
    {
        var measurements = new GlyphMeasurements(Glyphs);
        measurements.RememberKerning(previousGlyph: 11, glyph: 12, PixelSize, kerning);

        Assert.That(measurements.TryKerning(previousGlyph: 11, glyph: 12, PixelSize, out var answered), Is.True);
        Assert.That(answered, Is.EqualTo(kerning));
    }

    [Test]
    public void TryKerning_ThePairTheOtherWayRound_AnswersNothing()
    {
        var measurements = new GlyphMeasurements(Glyphs);
        measurements.RememberKerning(previousGlyph: 11, glyph: 12, PixelSize, kerning: -3);

        Assert.That(measurements.TryKerning(previousGlyph: 12, glyph: 11, PixelSize, out _), Is.False);
    }

    [Test]
    public void TryKerning_TheSamePairAtAnotherSize_AnswersNothing()
    {
        var measurements = new GlyphMeasurements(Glyphs);
        measurements.RememberKerning(previousGlyph: 11, glyph: 12, PixelSize, kerning: -3);

        Assert.That(measurements.TryKerning(previousGlyph: 11, glyph: 12, AnotherPixelSize, out _), Is.False);
    }

    [Test]
    public void TryKerning_MorePairsThanTheTableHoldsAtOnce_NeverAnswersAnotherPairsKerning()
    {
        var measurements = new GlyphMeasurements(Glyphs);
        RememberManyPairs(measurements);

        Assert.That(PairsAnsweredWithAnotherPairsKerning(measurements), Is.Zero);
    }

    [TestCase('A', 60)]
    [TestCase(0x4E00, 0)]
    [TestCase(0x10FFFF, Glyphs - 1)]
    public void TryGlyphFor_ACodePointItWasGiven_AnswersThatCodePointsGlyph(int codePoint, int glyph)
    {
        var measurements = new GlyphMeasurements(Glyphs);
        measurements.RememberGlyphFor(codePoint, glyph);

        Assert.That(measurements.TryGlyphFor(codePoint, out var answered), Is.True);
        Assert.That(answered, Is.EqualTo(glyph));
    }

    [Test]
    public void TryGlyphFor_ACodePointItWasNeverGiven_AnswersNothing()
    {
        var measurements = new GlyphMeasurements(Glyphs);
        measurements.RememberGlyphFor('A', glyph: 60);

        Assert.That(measurements.TryGlyphFor('B', out _), Is.False);
    }

    // The code points a face keeps are a table of slots as the kerned pairs are, so more of them than it
    // holds at once has to lose answers rather than cross them.
    [Test]
    public void TryGlyphFor_MoreCodePointsThanTheTableHoldsAtOnce_NeverAnswersAnotherCodePointsGlyph()
    {
        var measurements = new GlyphMeasurements(Glyphs);
        for (var codePoint = 0; codePoint < ManyCodePoints; codePoint++)
        {
            measurements.RememberGlyphFor(codePoint, GlyphForCodePoint(codePoint));
        }

        var wrong = 0;
        for (var codePoint = 0; codePoint < ManyCodePoints; codePoint++)
        {
            if (measurements.TryGlyphFor(codePoint, out var glyph)
                && glyph != GlyphForCodePoint(codePoint))
            {
                wrong++;
            }
        }

        Assert.That(wrong, Is.Zero);
    }

    /// <summary>
    /// Layout reads measurements on the frame thread while a glyph is rasterized on another, so both
    /// threads read and fill one cache at once (see <see cref="IFontFace"/>).
    /// </summary>
    [Test]
    public void TryKerning_WhileAnotherThreadFillsTheSameTable_NeverAnswersAnotherPairsKerning()
    {
        var measurements = new GlyphMeasurements(Glyphs);
        var wrongOnTheOtherThread = 0;
        var other = new ThreadOfItsOwn(() => wrongOnTheOtherThread = FillAndCheckManyPairs(measurements));

        var wrongHere = FillAndCheckManyPairs(measurements);

        other.Join();
        Assert.That(wrongHere, Is.Zero, "answers on this thread");
        Assert.That(wrongOnTheOtherThread, Is.Zero, "answers on the other thread");
    }

    /// <summary>A glyph that is this code point's own, so an answer meant for another one shows up.</summary>
    private static int GlyphForCodePoint(int codePoint) => codePoint % Glyphs;

    /// <summary>A kerning that is this pair's own, so an answer meant for another pair shows up.</summary>
    private static int KerningOf(int pair) => (pair % 23) - 11;

    private static int PreviousGlyphOf(int pair) => pair % GlyphsPairedWith;

    private static int GlyphOf(int pair) => pair / GlyphsPairedWith;

    private static void RememberManyPairs(GlyphMeasurements measurements)
    {
        for (var pair = 0; pair < ManyPairs; pair++)
        {
            measurements.RememberKerning(PreviousGlyphOf(pair), GlyphOf(pair), PixelSize, KerningOf(pair));
        }
    }

    private static int PairsAnsweredWithAnotherPairsKerning(GlyphMeasurements measurements)
    {
        var wrong = 0;
        for (var pair = 0; pair < ManyPairs; pair++)
        {
            if (measurements.TryKerning(PreviousGlyphOf(pair), GlyphOf(pair), PixelSize, out var kerning)
                && kerning != KerningOf(pair))
            {
                wrong++;
            }
        }

        return wrong;
    }

    private static int FillAndCheckManyPairs(GlyphMeasurements measurements)
    {
        RememberManyPairs(measurements);
        return PairsAnsweredWithAnotherPairsKerning(measurements);
    }

    private static GlyphMetrics BoxAtSize(int pixelSize) => ABox with { Advance = pixelSize };

    private static void RememberABoxAtEverySize(GlyphMeasurements measurements)
    {
        for (var size = 1; size <= ManySizes; size++)
        {
            measurements.RememberMetricsOf(glyph: 7, size, BoxAtSize(size));
        }
    }

    private static int SizesAnsweredWithAnotherSizesBox(GlyphMeasurements measurements)
    {
        var wrong = 0;
        for (var size = 1; size <= ManySizes; size++)
        {
            if (measurements.TryMetricsOf(glyph: 7, size, out var box) && box != BoxAtSize(size))
            {
                wrong++;
            }
        }

        return wrong;
    }
}
