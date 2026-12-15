// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Layout reads nothing but <see cref="IFontFace"/>, so every number here is arithmetic on
/// <see cref="BoxFontFace"/>'s own formulas and is written out exactly. At size 24 that face reports
/// ascent 18, descent 6 and line gap 3, so a line is 27 pixels tall and the first baseline is at 18.
/// </summary>
public class TextLayoutTests
{
    private const int Size = 24;

    /// <summary>The line height the face asks for at <see cref="Size"/>: 18 + 6 + 3.</summary>
    private const int LineHeight = 27;

    private const int FirstBaseline = 18;
    private const int SecondBaseline = FirstBaseline + LineHeight;
    private const int ThirdBaseline = SecondBaseline + LineHeight;

    // The glyphs these tests use, from the face's mapping, with their advances at size 24 beside them.
    private const int A = 34;      // advance 14
    private const int T = 53;      // advance 18
    private const int V = 55;      // advance 14
    private const int SmallA = 66; // advance 10
    private const int SmallB = 67; // advance 14
    private const int SmallC = 68; // advance 18
    private const int SmallD = 69; // advance 10
    private const int SmallE = 70; // advance 14
    private const int SmallF = 71; // advance 18
    private const int SmallO = 80; // advance 18
    private const int Smiley = 96; // advance 10, the first glyph above the BMP
    private const int Missing = 0; // advance 10

    /// <summary>Wider than any line these tests lay out, so nothing wraps unless a test means it to.</summary>
    private const int NoWrap = 1000;

    private readonly BoxFontFace _face = new();

    [Test]
    public void Of_TextThatFitsOneLine_PutsEachGlyphAtThePenOnTheFirstBaseline()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[8];

        var laidOut = TextLayout.Of("abc", _face, Size, NoWrap, glyphs);

        Assert.That(glyphs[..laidOut.GlyphCount].ToArray(), Is.EqualTo(new[]
        {
            new LaidOutGlyph(SmallA, 0, FirstBaseline),
            new LaidOutGlyph(SmallB, 10, FirstBaseline),
            new LaidOutGlyph(SmallC, 24, FirstBaseline),
        }));
        Assert.That(laidOut, Is.EqualTo(new LaidOutText(Size, 42, LineHeight, 1, 3, 0)));
    }

    [Test]
    public void Of_AWordThatPassesTheWidth_MovesTheWholeWordToTheNextLineAtTheLeftEdge()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[8];

        // "ab" ends at 24 and the space takes the pen to 36, where 'c' would end at 54, past 40.
        var laidOut = TextLayout.Of("ab cd", _face, Size, 40, glyphs);

        Assert.That(glyphs[..laidOut.GlyphCount].ToArray(), Is.EqualTo(new[]
        {
            new LaidOutGlyph(SmallA, 0, FirstBaseline),
            new LaidOutGlyph(SmallB, 10, FirstBaseline),
            new LaidOutGlyph(SmallC, 0, SecondBaseline),
            new LaidOutGlyph(SmallD, 18, SecondBaseline),
        }));
        Assert.That(laidOut, Is.EqualTo(new LaidOutText(Size, 28, 2 * LineHeight, 2, 4, 0)));
    }

    [Test]
    public void Of_AWordWiderThanTheWidth_BreaksItBetweenGlyphs()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[8];

        // 'a' then 'b' reach 24, within 25; 'c' would reach 42 and 'd' after it 28, so each starts a line.
        var laidOut = TextLayout.Of("abcd", _face, Size, 25, glyphs);

        Assert.That(glyphs[..laidOut.GlyphCount].ToArray(), Is.EqualTo(new[]
        {
            new LaidOutGlyph(SmallA, 0, FirstBaseline),
            new LaidOutGlyph(SmallB, 10, FirstBaseline),
            new LaidOutGlyph(SmallC, 0, SecondBaseline),
            new LaidOutGlyph(SmallD, 0, ThirdBaseline),
        }));
        Assert.That(laidOut, Is.EqualTo(new LaidOutText(Size, 24, 3 * LineHeight, 3, 4, 0)));
    }

    [Test]
    public void Of_ALineBreakAndACarriageReturnLineBreak_BothStartTheNextLineAtTheLeftEdge()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[8];

        var laidOut = TextLayout.Of("ab\ncd\r\nef", _face, Size, NoWrap, glyphs);

        Assert.That(glyphs[..laidOut.GlyphCount].ToArray(), Is.EqualTo(new[]
        {
            new LaidOutGlyph(SmallA, 0, FirstBaseline),
            new LaidOutGlyph(SmallB, 10, FirstBaseline),
            new LaidOutGlyph(SmallC, 0, SecondBaseline),
            new LaidOutGlyph(SmallD, 18, SecondBaseline),
            new LaidOutGlyph(SmallE, 0, ThirdBaseline),
            new LaidOutGlyph(SmallF, 14, ThirdBaseline),
        }));
        Assert.That(laidOut, Is.EqualTo(new LaidOutText(Size, 32, 3 * LineHeight, 3, 6, 0)));
    }

    [Test]
    public void Of_ALoneCarriageReturn_IsALineBreakOfItsOwn()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[4];

        var laidOut = TextLayout.Of("a\rb", _face, Size, NoWrap, glyphs);

        Assert.That(glyphs[..laidOut.GlyphCount].ToArray(), Is.EqualTo(new[]
        {
            new LaidOutGlyph(SmallA, 0, FirstBaseline),
            new LaidOutGlyph(SmallB, 0, SecondBaseline),
        }));
        Assert.That(laidOut.Lines, Is.EqualTo(2));
    }

    [Test]
    public void Of_ConsecutiveSpacesInsideALine_EachAdvanceThePen()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[4];

        // The space's advance is 12, so two of them take the pen from 10 to 34.
        var laidOut = TextLayout.Of("a  b", _face, Size, NoWrap, glyphs);

        Assert.That(glyphs[..laidOut.GlyphCount].ToArray(), Is.EqualTo(new[]
        {
            new LaidOutGlyph(SmallA, 0, FirstBaseline),
            new LaidOutGlyph(SmallB, 34, FirstBaseline),
        }));
        Assert.That(laidOut, Is.EqualTo(new LaidOutText(Size, 48, LineHeight, 1, 2, 0)));
    }

    [Test]
    public void Of_SpacesAtAWrapPoint_DoNotCountTowardTheLinesWidth()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[8];

        // "abc" ends at 42 and the three spaces take the pen to 78, past the width of 50. The line's width
        // is 42, where it would be 78 if the spaces that were dropped at the break counted.
        var laidOut = TextLayout.Of("abc   d", _face, Size, 50, glyphs);

        Assert.That(glyphs[..laidOut.GlyphCount].ToArray(), Is.EqualTo(new[]
        {
            new LaidOutGlyph(SmallA, 0, FirstBaseline),
            new LaidOutGlyph(SmallB, 10, FirstBaseline),
            new LaidOutGlyph(SmallC, 24, FirstBaseline),
            new LaidOutGlyph(SmallD, 0, SecondBaseline),
        }));
        Assert.That(laidOut, Is.EqualTo(new LaidOutText(Size, 42, 2 * LineHeight, 2, 4, 0)));
    }

    [Test]
    public void Of_TheEmptyString_IsNoLinesAndNoSize()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[4];

        var laidOut = TextLayout.Of("", _face, Size, NoWrap, glyphs);

        Assert.That(laidOut, Is.EqualTo(new LaidOutText(Size, 0, 0, 0, 0, 0)));
    }

    [Test]
    public void Of_TwoLines_SpacesTheirBaselinesByTheFacesOwnLineHeight()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[4];
        var metrics = _face.Metrics(Size);

        var laidOut = TextLayout.Of("a\nb", _face, Size, NoWrap, glyphs);

        Assert.That(metrics.Ascent + metrics.Descent + metrics.LineGap, Is.EqualTo(LineHeight));
        Assert.That(glyphs[1].Y - glyphs[0].Y, Is.EqualTo(LineHeight));
        Assert.That(glyphs[0].Y, Is.EqualTo(metrics.Ascent));
        Assert.That(laidOut.Height, Is.EqualTo(2 * LineHeight));
    }

    [Test]
    public void Of_ALineHeightTheCallerPasses_SpacesTheBaselinesByItInsteadOfTheFaces()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[4];

        var laidOut = TextLayout.Of("a\nb", _face, Size, NoWrap, glyphs, lineHeight: 40);

        Assert.That(glyphs[..laidOut.GlyphCount].ToArray(), Is.EqualTo(new[]
        {
            new LaidOutGlyph(SmallA, 0, FirstBaseline),
            new LaidOutGlyph(SmallB, 0, FirstBaseline + 40),
        }));
        Assert.That(laidOut.Height, Is.EqualTo(80));
    }

    [Test]
    public void Of_APairTheFaceKernsCloser_MovesTheSecondGlyphLeftByTheKerning()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[4];

        // 'A' advances 14 and the face kerns 'A' before 'V' by -3 at size 24.
        var laidOut = TextLayout.Of("AV", _face, Size, NoWrap, glyphs);

        Assert.That(glyphs[..laidOut.GlyphCount].ToArray(), Is.EqualTo(new[]
        {
            new LaidOutGlyph(A, 0, FirstBaseline),
            new LaidOutGlyph(V, 11, FirstBaseline),
        }));
        Assert.That(laidOut.Width, Is.EqualTo(25));
    }

    [Test]
    public void Of_APairTheFaceKernsApart_MovesTheSecondGlyphRightByTheKerning()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[4];

        // 'o' advances 18 and the face kerns 'o' before 'o' by +1 at size 24.
        var laidOut = TextLayout.Of("oo", _face, Size, NoWrap, glyphs);

        Assert.That(glyphs[..laidOut.GlyphCount].ToArray(), Is.EqualTo(new[]
        {
            new LaidOutGlyph(SmallO, 0, FirstBaseline),
            new LaidOutGlyph(SmallO, 19, FirstBaseline),
        }));
        Assert.That(laidOut.Width, Is.EqualTo(37));
    }

    [Test]
    public void Of_AKerningPairSplitByAWrap_LosesTheKerningBecauseTheSecondGlyphStartsALine()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[4];

        // 'A' ends at 14; 'T' kerned by -3 would end at 29, past 20, so it starts the next line at 0.
        var laidOut = TextLayout.Of("AT", _face, Size, 20, glyphs);

        Assert.That(glyphs[..laidOut.GlyphCount].ToArray(), Is.EqualTo(new[]
        {
            new LaidOutGlyph(A, 0, FirstBaseline),
            new LaidOutGlyph(T, 0, SecondBaseline),
        }));
    }

    [Test]
    public void Of_ASurrogatePair_IsOneCodePointAndOneGlyph()
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[4];

        var laidOut = TextLayout.Of("\U0001F600", _face, Size, NoWrap, glyphs);

        Assert.That(glyphs[..laidOut.GlyphCount].ToArray(), Is.EqualTo(new[]
        {
            new LaidOutGlyph(Smiley, 0, FirstBaseline),
        }));
        Assert.That(laidOut, Is.EqualTo(new LaidOutText(Size, 10, LineHeight, 1, 1, 0)));
    }

    // A high surrogate with nothing after it, a code point the face has no glyph for, and a control
    // character that is not a line break: all three are the face's missing glyph and all three are counted.
    // The code unit comes in as a number, because a lone surrogate cannot survive a string in an attribute.
    [TestCase(0xD83D)]
    [TestCase(0x00E9)]
    [TestCase('\t')]
    public void Of_ACodePointTheFaceCannotDraw_LaysOutTheMissingGlyphAndCountsIt(int codeUnit)
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[4];
        var text = string.Concat("a", ((char)codeUnit).ToString(), "b");

        var laidOut = TextLayout.Of(text, _face, Size, NoWrap, glyphs);

        Assert.That(glyphs[..laidOut.GlyphCount].ToArray(), Is.EqualTo(new[]
        {
            new LaidOutGlyph(SmallA, 0, FirstBaseline),
            new LaidOutGlyph(Missing, 10, FirstBaseline),
            new LaidOutGlyph(SmallB, 20, FirstBaseline),
        }));
        Assert.That(laidOut, Is.EqualTo(new LaidOutText(Size, 34, LineHeight, 1, 3, 1)));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Of_AWidthOfZeroOrBelow_ThrowsNamingTheWidthAndTheSmallestAllowed(int wrapWidth)
    {
        var glyphs = new LaidOutGlyph[4];

        var thrown = Assert.Throws<ArgumentOutOfRangeException>(
            () => TextLayout.Of("a", _face, Size, wrapWidth, glyphs));

        Assert.That(thrown!.ParamName, Is.EqualTo("wrapWidth"));
        Assert.That(
            thrown.Message,
            Does.Contain(wrapWidth.ToString(CultureInfo.InvariantCulture)).And.Contain("1"));
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(TextLayout.LargestPixelSize + 1)]
    public void Of_APixelSizeOutsideTheLimit_ThrowsNamingTheSizeAndTheLimit(int pixelSize)
    {
        var glyphs = new LaidOutGlyph[4];

        var thrown = Assert.Throws<ArgumentOutOfRangeException>(
            () => TextLayout.Of("a", _face, pixelSize, NoWrap, glyphs));

        Assert.That(thrown!.ParamName, Is.EqualTo("pixelSize"));
    }

    [Test]
    public void Of_AGlyphBufferTooSmallForTheText_ThrowsNamingTheBuffersLengthAndTheText()
    {
        var glyphs = new LaidOutGlyph[2];

        var thrown = Assert.Throws<ArgumentException>(
            () => TextLayout.Of("abc", _face, Size, NoWrap, glyphs));

        Assert.That(thrown!.ParamName, Is.EqualTo("glyphs"));
        Assert.That(thrown.Message, Does.Contain("2").And.Contain("3"));
    }

    [Test]
    public void Of_AGlyphBufferExactlyAsLongAsTheGlyphsItHolds_Fits()
    {
        var glyphs = new LaidOutGlyph[3];

        var laidOut = TextLayout.Of("abc", _face, Size, NoWrap, glyphs);

        Assert.That(laidOut.GlyphCount, Is.EqualTo(3));
    }

    [Test]
    public void Of_ASpace_TakesNoRoomInTheGlyphBufferBecauseItHasNothingToDraw()
    {
        var glyphs = new LaidOutGlyph[2];

        var laidOut = TextLayout.Of("a b", _face, Size, NoWrap, glyphs);

        Assert.That(laidOut.GlyphCount, Is.EqualTo(2));
    }
}
