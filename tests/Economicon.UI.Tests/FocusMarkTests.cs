// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The mark that shows which widget the keyboard belongs to. A player who has put the mouse aside has only
/// this to go by, so it is drawn round the whole of the focused widget, over whatever the widget itself drew,
/// and under the same clip, so a focus scrolled out of sight shows nothing.
/// </summary>
[TestFixture]
internal sealed class FocusMarkTests
{
    private const int PixelSize = 2;
    private const int Screen = 100;
    private const int ButtonHeight = 20;

    private static readonly LaidOutRect Frame = new(0, 0, Screen, Screen);

    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private int _first;
    private int _second;

    [SetUp]
    public void BuildTheScreen()
    {
        _tree = new WidgetTree();
        _first = AButton();
        _second = AButton();
        _tree.LayOut(Screen, Screen);
        _list = new UiDrawList(new DrawQuad[16], new DrawGlyphRun[8], new LaidOutGlyph[64]);
    }

    [Test]
    public void FocusMark_TheNeutralLookTheEngineDrawsBy_IsAMarkOfSomeThickness()
    {
        Assert.Multiple(() =>
        {
            Assert.That(NeutralLook.FocusMarkThickness, Is.Positive);
            Assert.That(NeutralLook.FocusMark.Alpha, Is.Positive, "a mark nothing can see is no mark");
        });
    }

    [Test]
    public void WriteDrawList_TheFocusedWidget_PutsTheMarkRoundEachOfItsFourEdges()
    {
        var thick = NeutralLook.FocusMarkThickness;
        _tree.Focus(_second);

        WriteTheScreen();

        Assert.That(
            TheMark(),
            Is.EqualTo(new[]
            {
                new LaidOutRect(0, ButtonHeight, Screen, thick),
                new LaidOutRect(0, (2 * ButtonHeight) - thick, Screen, thick),
                new LaidOutRect(0, ButtonHeight + thick, thick, ButtonHeight - (2 * thick)),
                new LaidOutRect(Screen - thick, ButtonHeight + thick, thick, ButtonHeight - (2 * thick)),
            }));
    }

    /// <summary>
    /// A theme is what the mark is drawn by: it styles <c>engine:focus-mark</c>, a slot that is no widget
    /// kind, and the colour and the thickness it sets there are the mark's, in place of the neutral ones.
    /// </summary>
    [Test]
    public void WriteDrawList_AThemeThatStylesTheFocusMark_DrawsItInThatColourAndThickness()
    {
        const int thick = 5;
        var marked = new Rgba(200, 40, 40, 255);
        _tree.Restyle(Themes.Resolved(Themes.Style(WidgetTree.FocusMark, $$"""
            "accent": "#c82828",
            "thickness": { "pixels": {{thick}} }
            """)));
        _tree.Focus(_second);

        WriteTheScreen();

        Assert.That(
            TheMarkTinted(marked),
            Is.EqualTo(new[]
            {
                new LaidOutRect(0, ButtonHeight, Screen, thick),
                new LaidOutRect(0, (2 * ButtonHeight) - thick, Screen, thick),
                new LaidOutRect(0, ButtonHeight + thick, thick, ButtonHeight - (2 * thick)),
                new LaidOutRect(Screen - thick, ButtonHeight + thick, thick, ButtonHeight - (2 * thick)),
            }));
    }

    /// <summary>
    /// A theme that gives the mark no thickness draws none: a screen that marks the keyboard another way -
    /// a field showing its caret - is not to have a box round it as well.
    /// </summary>
    [Test]
    public void WriteDrawList_AThemeThatGivesTheMarkNoThickness_PutsNoMarkInTheList()
    {
        _tree.Restyle(Themes.Resolved(Themes.Style(WidgetTree.FocusMark, """
            "accent": "#c82828",
            "thickness": { "pixels": 0 }
            """)));
        _tree.Focus(_second);

        WriteTheScreen();

        Assert.That(_list.Quads.Length, Is.EqualTo(_tree.Count - 1), "the buttons' faces and nothing else");
    }

    [Test]
    public void WriteDrawList_WithNothingFocused_PutsNoMarkInTheList()
    {
        WriteTheScreen();

        Assert.That(TheMark(), Is.Empty);
    }

    [Test]
    public void WriteDrawList_TheFocusedWidget_PutsTheMarkAfterWhatEveryWidgetDrew()
    {
        _tree.Focus(_first);

        WriteTheScreen();

        Assert.That(
            Array.FindIndex(_list.Quads.ToArray(), quad => quad.Tint == NeutralLook.FocusMark),
            Is.EqualTo(_list.Quads.Length - 4),
            "the mark is the last thing written, so nothing is drawn over it");
    }

    [Test]
    public void WriteDrawList_AFocusMarkTheListHasNoRoomFor_SaysSoRatherThanWritingHalfOfIt()
    {
        var full = new UiDrawList(new DrawQuad[2], new DrawGlyphRun[8], new LaidOutGlyph[64]);
        full.StartFrame(Frame);
        _tree.Focus(_first);

        var refused = Assert.Throws<InvalidOperationException>(() => _tree.WriteDrawList(full));

        Assert.That(refused!.Message, Does.Contain("focus"));
    }

    [Test]
    public void WriteDrawList_TheFocusOfAWidgetAScrollContainerHidesEntirely_PutsNoMarkInTheList()
    {
        var tree = new WidgetTree();
        var scroll = tree.Add(
            WidgetTree.Root, tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Height = ButtonHeight });
        tree.Add(
            scroll,
            tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Height = ButtonHeight },
            new ButtonWidget("buy", new FixedAdvanceFontFace(), PixelSize));
        var hidden = tree.Add(
            scroll,
            tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Height = ButtonHeight },
            new ButtonWidget("sell", new FixedAdvanceFontFace(), PixelSize));
        tree.LayOut(Screen, Screen);

        // The container is at its top and the focus is taken by hand, so nothing scrolls the hidden button in.
        tree.Focus(hidden);
        tree.ScrollTo(scroll, 0);
        tree.LayOut(Screen, Screen);
        _list.StartFrame(Frame);
        tree.WriteDrawList(_list);

        Assert.That(TheMark(), Is.Empty, "the mark is clipped away with the widget it belongs to");
    }

    private void WriteTheScreen()
    {
        _list.StartFrame(Frame);
        _tree.WriteDrawList(_list);
    }

    private LaidOutRect[] TheMark() => TheMarkTinted(NeutralLook.FocusMark);

    private LaidOutRect[] TheMarkTinted(Rgba tint) =>
        [.. _list.Quads.ToArray().Where(quad => quad.Tint == tint).Select(quad => quad.Rectangle)];

    private int AButton() => _tree.Add(
        WidgetTree.Root,
        _tree.KindFor(WidgetTree.Button),
        new WidgetLayout { Height = ButtonHeight },
        new ButtonWidget("buy", new FixedAdvanceFontFace(), PixelSize));
}
