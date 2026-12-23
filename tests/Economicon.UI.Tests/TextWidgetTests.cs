// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The <c>engine:text</c> kind, read by its own state and by what it writes to a draw list, with no window
/// anywhere: the glyphs it laid out, the lines a box narrower than the text puts them on, and the one run it
/// writes in the colour the looks hold.
/// </summary>
[TestFixture]
internal sealed class TextWidgetTests
{
    // Every glyph of the test face advances exactly one pixel size, so a box of n units holds n characters.
    private const int PixelSize = 2;
    private const string Word = "cabbages";
    private const int Characters = 8;
    private const int BoxWideEnough = Characters * PixelSize;
    private const int BoxHalfAsWide = BoxWideEnough / 2;
    private const int ScreenHeight = 200;

    private const string InkWritten = "#0a141e";

    private static readonly Rgba Ink = new(10, 20, 30, 255);

    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private TextWidget _text = null!;
    private int _widget;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _text = new TextWidget(Word, new FixedAdvanceFontFace(), PixelSize);
        _widget = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Text), new WidgetLayout { Grow = 1 }, _text);
        _list = new UiDrawList(new DrawQuad[8], new DrawGlyphRun[8], new LaidOutGlyph[64]);
    }

    [Test]
    public void LayOut_TextThatFitsItsBox_TakesOneLineAsWideAsItsCharacters()
    {
        _tree.LayOut(BoxWideEnough, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_text.LaidOut.Lines, Is.EqualTo(1));
            Assert.That(_text.LaidOut.Width, Is.EqualTo(BoxWideEnough));
            Assert.That(_text.LaidOut.GlyphCount, Is.EqualTo(Characters));
        });
    }

    [Test]
    public void LayOut_TextWiderThanItsBox_WrapsIntoItAndKeepsEveryGlyph()
    {
        _tree.LayOut(BoxHalfAsWide, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_text.LaidOut.Lines, Is.EqualTo(2), "half the width takes twice the lines");
            Assert.That(_text.LaidOut.Width, Is.LessThanOrEqualTo(BoxHalfAsWide));
            Assert.That(
                _text.LaidOut.GlyphCount, Is.EqualTo(Characters), "nothing is dropped or shortened");
        });
    }

    [Test]
    public void LayOut_ABoxNarrowerThanOneGlyph_PutsEveryCharacterOnALineOfItsOwn()
    {
        _tree.LayOut(1, ScreenHeight);

        Assert.That(_text.LaidOut.Lines, Is.EqualTo(Characters));
    }

    [Test]
    public void WriteDrawList_TextInABox_WritesOneRunAtItsBoxInItsStylesForeground()
    {
        _tree.Restyle(Themes.Resolved(Themes.Style(WidgetTree.Text, $"\"foreground\": \"{InkWritten}\"")));
        _tree.LayOut(BoxWideEnough, ScreenHeight);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, WidgetLooks.Neutral);

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads.Length, Is.Zero, "text paints no background of its own");
            Assert.That(_list.GlyphRuns.Length, Is.EqualTo(1));
            Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(Ink));
            Assert.That(_list.GlyphRuns[0].PixelSize, Is.EqualTo(PixelSize));
            Assert.That(_list.GlyphRuns[0].GlyphCount, Is.EqualTo(Characters));
            Assert.That(_list.GlyphRuns[0].X, Is.EqualTo(_tree.ContentBoxOf(_widget).X));
            Assert.That(_list.GlyphRuns[0].Y, Is.EqualTo(_tree.ContentBoxOf(_widget).Y));
        });
    }

    [Test]
    public void WriteDrawList_TextNoThemeStyles_WritesItsRunInTheEnginesNeutralInk()
    {
        _tree.LayOut(BoxWideEnough, ScreenHeight);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, WidgetLooks.Neutral);

        Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(WidgetLooks.Neutral.Text));
    }

    [Test]
    public void LayOut_TextWhoseStyleSetsAFontSize_LaysItOutAndDrawsItAtThatSize()
    {
        _tree.Restyle(Themes.Resolved(
            Themes.Style(WidgetTree.Text, "\"fontSize\": { \"pixels\": 4 }")));

        _tree.LayOut(BoxWideEnough, ScreenHeight);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, WidgetLooks.Neutral);

        Assert.Multiple(() =>
        {
            Assert.That(_text.PixelSize, Is.EqualTo(4));
            Assert.That(_list.GlyphRuns[0].PixelSize, Is.EqualTo(4));
            Assert.That(_text.LaidOut.Lines, Is.EqualTo(2), "twice the size takes twice the lines");
        });
    }

    [Test]
    public void LayOut_AfterATextsStyleStoppedSettingAFontSize_GoesBackToItsOwnSize()
    {
        _tree.Restyle(Themes.Resolved(
            Themes.Style(WidgetTree.Text, "\"fontSize\": { \"pixels\": 4 }")));
        _tree.LayOut(BoxWideEnough, ScreenHeight);

        _tree.Restyle(ResolvedTheme.Nothing);
        _tree.LayOut(BoxWideEnough, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_text.PixelSize, Is.EqualTo(PixelSize));
            Assert.That(_text.LaidOut.Lines, Is.EqualTo(1));
        });
    }

    [Test]
    public void WriteDrawList_TextSetToNothing_WritesNoRunAtAll()
    {
        _text.Text = string.Empty;
        _tree.LayOut(BoxWideEnough, ScreenHeight);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, WidgetLooks.Neutral);

        Assert.That(_list.GlyphRuns.Length, Is.Zero);
    }

    [Test]
    public void LayOut_AfterTheTextChangedButTheBoxDidNot_LaysTheTextOutAgain()
    {
        _tree.LayOut(BoxWideEnough, ScreenHeight);

        _text.Text = "pea";
        _tree.LayOut(BoxWideEnough, ScreenHeight);

        Assert.That(_text.LaidOut.GlyphCount, Is.EqualTo(3));
    }

    [Test]
    public void WriteDrawList_MoreGlyphsThanTheListHoldsRoomFor_ThrowsNamingBothCounts()
    {
        var small = new UiDrawList(new DrawQuad[8], new DrawGlyphRun[8], new LaidOutGlyph[Characters - 1]);
        _tree.LayOut(BoxWideEnough, ScreenHeight);
        small.StartFrame(_tree.RectangleOf(WidgetTree.Root));

        Assert.That(
            () => _tree.WriteDrawList(small, WidgetLooks.Neutral),
            Throws.ArgumentException
                .With.Message.Contains(Characters.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }
}
