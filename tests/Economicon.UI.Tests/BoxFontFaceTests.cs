// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;
using NUnit.Framework.Constraints;

namespace Economicon.UI.Tests;

/// <summary>
/// The generated face answers exactly what its arithmetic says, in numbers written out here: everything
/// layout and pixel tests later assert rests on these being exact.
/// </summary>
public class BoxFontFaceTests
{
    private const int Size = 16;

    // Glyphs of the code points these tests use, from the face's own mapping.
    private const int Space = 1;
    private const int A = 34;
    private const int B = 35;
    private const int T = 53;
    private const int V = 55;
    private const int O = 80;
    private const int Missing = 0;

    private readonly BoxFontFace _face = new();

    [TestCase(16, 12, 4, 2)]
    [TestCase(24, 18, 6, 3)]
    [TestCase(10, 7, 2, 1)]
    [TestCase(1, 0, 0, 0)]
    public void Metrics_AtAPixelSize_AreThatFractionOfIt(int pixelSize, int ascent, int descent, int lineGap)
    {
        Assert.That(_face.Metrics(pixelSize), Is.EqualTo(new FontMetrics(ascent, descent, lineGap)));
    }

    [TestCase(' ', Space)]
    [TestCase('A', A)]
    [TestCase('T', T)]
    [TestCase('V', V)]
    [TestCase('o', O)]
    [TestCase('~', 95)]
    [TestCase(0x1F600, 96)]
    [TestCase(0x1F60F, 111)]
    public void GlyphFor_ACodePointTheFaceCovers_IsItsPlaceInTheCoveredRange(int codePoint, int glyph)
    {
        Assert.That(_face.GlyphFor(codePoint), Is.EqualTo(glyph));
    }

    // 31 and 127 sit just outside the ASCII range, 0x1F5FF and 0x1F610 just outside the one above the BMP;
    // 0xD800 is a lone surrogate, which layout has to lay out as the missing glyph (outcome 3).
    [TestCase(31)]
    [TestCase(127)]
    [TestCase(0x1F5FF)]
    [TestCase(0x1F610)]
    [TestCase(0xD800)]
    [TestCase(0)]
    public void GlyphFor_ACodePointTheFaceDoesNotCover_IsTheMissingGlyph(int codePoint)
    {
        Assert.That(_face.GlyphFor(codePoint), Is.EqualTo(_face.MissingGlyph).And.EqualTo(Missing));
    }

    [TestCase(Space, 8, 0, 0, 0, 0, TestName = "{m}(the space glyph advances and draws nothing)")]
    [TestCase(Missing, 7, 1, -8, 5, 8, TestName = "{m}(the missing glyph)")]
    [TestCase(A, 10, 1, -8, 8, 8, TestName = "{m}(A)")]
    [TestCase(B, 12, 1, -10, 10, 10, TestName = "{m}(B)")]
    [TestCase(36, 7, 1, -8, 5, 8, TestName = "{m}(C)")]
    public void MetricsOf_AGlyph_IsABoxOnTheBaselineSizedByTheGlyph(
        int glyph, int advance, int left, int top, int width, int height)
    {
        Assert.That(
            _face.MetricsOf(glyph, Size),
            Is.EqualTo(new GlyphMetrics(advance, left, top, width, height)));
    }

    [TestCase(A, V, 16, -2, TestName = "{m}(A before V)")]
    [TestCase(A, T, 16, -2, TestName = "{m}(A before T)")]
    [TestCase(A, V, 24, -3, TestName = "{m}(A before V at a larger size)")]
    [TestCase(O, O, 16, 1, TestName = "{m}(o before o kerns the other way)")]
    public void Kerning_APairTheFaceKerns_IsThatFractionOfThePixelSize(
        int previousGlyph, int glyph, int pixelSize, int kerning)
    {
        Assert.That(_face.Kerning(previousGlyph, glyph, pixelSize), Is.EqualTo(kerning));
    }

    [TestCase(A, B)]
    [TestCase(V, A)]
    [TestCase(Space, A)]
    [TestCase(O, A)]
    public void Kerning_APairTheFaceDoesNotKern_IsZero(int previousGlyph, int glyph)
    {
        Assert.That(_face.Kerning(previousGlyph, glyph, Size), Is.Zero);
    }

    [Test]
    public void Rasterize_AGlyph_WritesAFullyCoveredOutlineAroundAnInteriorOfItsOwn()
    {
        // A at size 16 is an 8 by 8 box: 255 on its edge, 2 * 34 + 1 inside.
        const byte Edge = BoxFontFace.Edge;
        const byte Inside = 69;
        var coverage = new byte[8 * 8];

        _face.Rasterize(A, Size, coverage, 8);

        Assert.That(coverage, Is.EqualTo(new byte[]
        {
            Edge, Edge, Edge, Edge, Edge, Edge, Edge, Edge,
            Edge, Inside, Inside, Inside, Inside, Inside, Inside, Edge,
            Edge, Inside, Inside, Inside, Inside, Inside, Inside, Edge,
            Edge, Inside, Inside, Inside, Inside, Inside, Inside, Edge,
            Edge, Inside, Inside, Inside, Inside, Inside, Inside, Edge,
            Edge, Inside, Inside, Inside, Inside, Inside, Inside, Edge,
            Edge, Inside, Inside, Inside, Inside, Inside, Inside, Edge,
            Edge, Edge, Edge, Edge, Edge, Edge, Edge, Edge,
        }));
    }

    [Test]
    public void Rasterize_TwoGlyphsOfTheSameSize_WriteDifferentCoverage()
    {
        var a = new byte[5 * 8];
        var c = new byte[5 * 8];

        _face.Rasterize(Missing, Size, a, 5);
        _face.Rasterize(36, Size, c, 5);

        Assert.That(a, Is.Not.EqualTo(c));
    }

    // Columns 8 to 10 are past A's 8 columns. A rasterizer that wrote its rows one after the other and
    // ignored the stride would spill into them, because 8 rows of 8 bytes fit inside 8 rows of 11.
    [TestCase(8)]
    [TestCase(9)]
    [TestCase(10)]
    public void Rasterize_IntoARowWiderThanTheGlyph_LeavesTheColumnsPastTheGlyphAlone(int column)
    {
        const int Stride = 11;
        const int AnInteriorRow = 3;
        var coverage = new byte[Stride * 8];
        Array.Fill(coverage, (byte)7);

        _face.Rasterize(A, Size, coverage, Stride);

        Assert.That(coverage[(AnInteriorRow * Stride) + column], Is.EqualTo(7));
    }

    [Test]
    public void Rasterize_AGlyphWithNothingToDraw_WritesNothing()
    {
        var coverage = new byte[4];
        Array.Fill(coverage, (byte)7);

        _face.Rasterize(Space, Size, coverage, 1);

        Assert.That(coverage, Is.All.EqualTo(7));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void APixelSizeThatIsNotPositive_IsRefusedByEveryMemberThatTakesOne_NamingIt(int pixelSize)
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => _face.Metrics(pixelSize), PixelSizeRefused(pixelSize));
            Assert.That(() => _face.MetricsOf(A, pixelSize), PixelSizeRefused(pixelSize));
            Assert.That(() => _face.Kerning(A, V, pixelSize), PixelSizeRefused(pixelSize));
            Assert.That(() => _face.Rasterize(A, pixelSize, new byte[64], 8), PixelSizeRefused(pixelSize));
        });
    }

    [TestCase(-1)]
    [TestCase(112)]
    public void AGlyphTheFaceDoesNotHave_IsRefusedByEveryMemberThatTakesOne_NamingIt(int glyph)
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => _face.MetricsOf(glyph, Size), GlyphRefused(glyph));
            Assert.That(() => _face.Kerning(glyph, A, Size), GlyphRefused(glyph));
            Assert.That(() => _face.Kerning(A, glyph, Size), GlyphRefused(glyph));
            Assert.That(() => _face.Rasterize(glyph, Size, new byte[64], 8), GlyphRefused(glyph));
        });
    }

    [Test]
    public void Rasterize_IntoARowNarrowerThanTheGlyph_IsRefused_NamingTheStrideAndTheGlyphsWidth()
    {
        Assert.That(
            () => _face.Rasterize(A, Size, new byte[64], 7),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("7").And.Message.Contains("8"));
    }

    [Test]
    public void Rasterize_IntoABufferTooSmallForTheGlyph_IsRefused_NamingWhatItHoldsAndWhatIsNeeded()
    {
        Assert.That(
            () => _face.Rasterize(A, Size, new byte[63], 8),
            Throws.InstanceOf<ArgumentException>().With.Message.Contains("63").And.Message.Contains("64"));
    }

    private static ContainsConstraint PixelSizeRefused(int pixelSize) =>
        Throws.InstanceOf<ArgumentOutOfRangeException>()
            .With.Message.Contains(pixelSize.ToString(CultureInfo.InvariantCulture));

    private static ContainsConstraint GlyphRefused(int glyph) =>
        Throws.InstanceOf<ArgumentOutOfRangeException>()
            .With.Message.Contains(glyph.ToString(CultureInfo.InvariantCulture));
}
