// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The fixed-advance face answers in whole multiples of the pixel size and nothing else, which is what lets a
/// table test state a cell's text width in whole units rather than adding advances up.
/// </summary>
public class FixedAdvanceFontFaceTests
{
    private const int Size = 16;

    private readonly FixedAdvanceFontFace _face = new();

    [TestCase(1)]
    [TestCase(7)]
    [TestCase(16)]
    [TestCase(37)]
    [TestCase(512)]
    public void Metrics_AtAPixelSize_AreWholeMultiplesOfIt(int pixelSize)
    {
        Assert.That(
            _face.Metrics(pixelSize),
            Is.EqualTo(new FontMetrics(2 * pixelSize, pixelSize, pixelSize)));
    }

    [TestCase(1)]
    [TestCase(7)]
    [TestCase(16)]
    [TestCase(512)]
    public void MetricsOf_EveryGlyphOfTheFace_AdvancesExactlyThePixelSize(int pixelSize)
    {
        var advances = new HashSet<int>();
        for (var glyph = 0; glyph <= FixedAdvanceFontFace.LastGlyph; glyph++)
        {
            advances.Add(_face.MetricsOf(glyph, pixelSize).Advance);
        }

        Assert.That(advances, Is.EquivalentTo(new[] { pixelSize }));
    }

    [TestCase('A', 'V')]
    [TestCase('o', 'o')]
    [TestCase(' ', 'A')]
    public void Kerning_AnyPair_IsZero(char previous, char next)
    {
        Assert.That(_face.Kerning(_face.GlyphFor(previous), _face.GlyphFor(next), Size), Is.Zero);
    }

    [Test]
    public void Of_TwoDifferentStringsOfTheSameLength_AreTheSameWidth()
    {
        var first = Width("ABCDE");
        var second = Width("wx.9z");

        Assert.That(first, Is.EqualTo(second));
    }

    [TestCase("A", 1, 16)]
    [TestCase("Trade route", 11, 16)]
    [TestCase("1234567890", 10, 7)]
    [TestCase("1234567890", 10, 1)]
    public void Of_TextWithoutSpaces_IsItsLengthTimesThePixelSize(
        string text, int characters, int pixelSize)
    {
        Assert.That(Width(text, pixelSize), Is.EqualTo(characters * pixelSize));
    }

    [Test]
    public void Rasterize_TwoGlyphs_WriteDifferentCoverage()
    {
        var a = Coverage(_face.GlyphFor('A'));
        var b = Coverage(_face.GlyphFor('B'));

        Assert.That(a, Is.Not.EqualTo(b));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void MetricsOf_APixelSizeThatIsNotPositive_Throws(int pixelSize)
    {
        Assert.That(
            () => _face.MetricsOf(_face.GlyphFor('A'), pixelSize),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [TestCase(-1)]
    [TestCase(FixedAdvanceFontFace.LastGlyph + 1)]
    public void MetricsOf_AGlyphTheFaceHasNot_Throws(int glyph)
    {
        Assert.That(() => _face.MetricsOf(glyph, Size), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    private int Width(string text, int pixelSize = Size)
    {
        var glyphs = new LaidOutGlyph[text.Length];
        return TextLayout.Of(text, _face, pixelSize, int.MaxValue, glyphs).Width;
    }

    private byte[] Coverage(int glyph)
    {
        var box = _face.MetricsOf(glyph, Size);
        var coverage = new byte[box.Width * box.Height];
        _face.Rasterize(glyph, Size, coverage, box.Width);
        return coverage;
    }
}
