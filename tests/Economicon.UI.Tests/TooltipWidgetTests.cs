// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The <c>engine:tooltip</c> kind, read by its own state and by what it writes to a draw list, with no window
/// anywhere: when it opens, when it closes again, where it is placed at each corner of the screen, and that
/// it is drawn over everything else in the frame. The clock is the pointer frames the test reports.
/// </summary>
[TestFixture]
internal sealed class TooltipWidgetTests
{
    private const int Screen = 100;
    private const int PixelSize = 2;
    private const int Delay = 100;

    /// <summary>How wide and how tall the widget the tooltip belongs to is.</summary>
    private const int Owner = 20;

    private const string Note = "a hint here";

    /// <summary>The space between the note and the left and right edges of the tooltip.</summary>
    private const int Across = 2;

    /// <summary>The same above and below it.</summary>
    private const int Down = 1;

    /// <summary>The note is eleven characters at <see cref="PixelSize"/>, inside its own padding.</summary>
    private const int Width = (11 * PixelSize) + (2 * Across);

    /// <summary>One line of the fixed-advance face, which is four pixel sizes, inside the same padding.</summary>
    private const int Height = (4 * PixelSize) + (2 * Down);

    /// <summary>What the note wraps at, which is wider than the note, so it stays one line.</summary>
    private const int WidestLine = 40;

    /// <summary>
    /// A style for the tooltip kind setting the two colours it draws by and how long it waits, so a tooltip
    /// drawn or opened from the wrong value shows up as the wrong colour or at the wrong moment.
    /// </summary>
    private static readonly string Styled = Themes.Style(
        WidgetTree.Tooltip,
        $$"""
        "background": "#010101",
        "foreground": "#020202",
        "delay": { "milliseconds": {{Delay}} }
        """);

    private static readonly Rgba Background = new(1, 1, 1, 255);
    private static readonly Rgba Ink = new(2, 2, 2, 255);

    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private TooltipWidget _tooltip = null!;
    private int _note;
    private int _owner;
    private int _under;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _tree.Restyle(Themes.Resolved(Styled));
        _owner = AButton(_tree, WidgetTree.Root);

        // The tooltip is added before the widget it covers, so a frame that wrote the widgets in the order
        // they were added would draw that one over the tooltip.
        _tooltip = ANote();
        _note = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Tooltip), default, _tooltip);
        _under = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Width = Screen, Height = Screen - Owner },
            new ButtonWidget("under", new FixedAdvanceFontFace(), PixelSize));
        _tooltip.Owner = _tree.HandleOf(_owner);
        _list = new UiDrawList(new DrawQuad[8], new DrawGlyphRun[8], new LaidOutGlyph[64]);
        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void IsOpen_ThePointerRestingOnItsWidgetForLessThanTheDelay_IsClosed()
    {
        Point(Owner / 2, 0);
        Point(Owner / 2, Delay - 1);

        Assert.That(_tooltip.IsOpen(_tree, Delay), Is.False);
    }

    [Test]
    public void IsOpen_ThePointerRestingOnItsWidgetForTheWholeDelay_IsOpen()
    {
        Point(Owner / 2, 0);
        Point(Owner / 2, Delay);

        Assert.That(_tooltip.IsOpen(_tree, Delay), Is.True);
    }

    [Test]
    public void IsOpen_AfterThePointerLeavesTheWidgetItBelongsTo_IsClosedAgain()
    {
        Point(Owner / 2, 0);
        Point(Owner / 2, Delay);

        Point(Screen - 1, Delay + 1);

        Assert.That(_tooltip.IsOpen(_tree, Delay), Is.False);
    }

    [Test]
    public void IsOpen_ThePointerRestingSomewhereElseForTheDelay_IsClosed()
    {
        Point(Screen - 1, 0);
        Point(Screen - 1, Delay * 10);

        Assert.That(_tooltip.IsOpen(_tree, Delay), Is.False);
    }

    [Test]
    public void IsOpen_AfterThePointerLeftTheScreenAltogether_IsClosed()
    {
        Point(Owner / 2, 0);
        Point(Owner / 2, Delay);

        _tree.ReportThePointerLeft();

        Assert.That(_tooltip.IsOpen(_tree, Delay), Is.False);
    }

    /// <summary>
    /// An agent reads a screen as a tree and cannot look at it, so a tooltip nothing is showing has to read
    /// as a widget the screen is not showing: a note that is on the screen only while it is open is on the
    /// screen only while the tree says so (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void IsShown_ATooltipThePointerHasRestedOnItsWidgetFor_IsShownInTheTree()
    {
        Point(Owner / 2, 0);
        Point(Owner / 2, Delay);

        Assert.That(_tree.IsShown(_note), Is.True);
    }

    [Test]
    public void IsShown_ATooltipThePointerNeverRestedOn_IsNotShownInTheTree()
    {
        Point(Screen - 1, 0);
        Point(Screen - 1, Delay * 10);

        Assert.That(_tree.IsShown(_note), Is.False);
    }

    [Test]
    public void IsShown_AfterThePointerLeavesTheWidgetTheOpenTooltipBelongsTo_IsNotShownInTheTree()
    {
        Point(Owner / 2, 0);
        Point(Owner / 2, Delay);

        Point(Screen - 1, Delay + 1);

        Assert.That(_tree.IsShown(_note), Is.False);
    }

    /// <summary>
    /// A tooltip is laid out against the screen and the widget it is about rather than by the container
    /// holding it, so the box in the tree is not the box it is drawn in. An agent driving a screen has to be
    /// able to read where a note really stands and how big the padding of its layout file made it
    /// (.claude/rules/visibility.md), which is what the kind reports.
    /// </summary>
    [Test]
    public void Take_AnOpenTooltip_ReportsTheBoxItIsReallyDrawnIn()
    {
        Point(Owner / 2, 0);
        Point(Owner / 2, Delay);
        _tree.LayOut(Screen, Screen);

        var copy = new ScreenCopy();
        copy.Take(_tree, frame: 1);

        // Under the widget it is about, which starts the screen's own column, so it is at the left edge and
        // one owner's height down; as wide and as tall as its one line of text inside its own padding.
        Assert.That(
            Fields.Of(copy, _note),
            Is.EqualTo($"x=0 y={Owner} width={Width} height={Height}"));
    }

    [Test]
    public void IsOpen_ATooltipWhoseWidgetIsGone_IsClosed()
    {
        Point(Owner / 2, 0);
        Point(Owner / 2, Delay);

        _tree.Clear();

        Assert.That(_tooltip.IsOpen(_tree, Delay), Is.False);
    }

    [TestCase(MainAlignment.Start, CrossAlignment.Start, 0, Owner, TestName = "the top left corner")]
    [TestCase(
        MainAlignment.Start, CrossAlignment.End, Screen - Width, Owner, TestName = "the top right corner")]
    [TestCase(
        MainAlignment.End,
        CrossAlignment.Start,
        0,
        Screen - Owner - Height,
        TestName = "the bottom left corner")]
    [TestCase(
        MainAlignment.End,
        CrossAlignment.End,
        Screen - Width,
        Screen - Owner - Height,
        TestName = "the bottom right corner")]
    public void LayOut_ATooltipAtACornerOfTheScreen_IsPlacedWhollyInsideIt(
        MainAlignment down, CrossAlignment across, int x, int y)
    {
        var tree = new WidgetTree();
        var owner = AButton(tree, WidgetTree.Root);
        var tooltip = ANote();
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Tooltip), default, tooltip);
        tooltip.Owner = tree.HandleOf(owner);
        tree.SetLayout(WidgetTree.Root, new WidgetLayout { MainAlignment = down, CrossAlignment = across });

        tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(tooltip.Box, Is.EqualTo(new LaidOutRect(x, y, Width, Height)));
            Assert.That(
                tree.RectangleOf(WidgetTree.Root).IntersectedWith(tooltip.Box),
                Is.EqualTo(tooltip.Box),
                "wholly inside the screen");
        });
    }

    [Test]
    public void WriteDrawList_AnOpenTooltipOverAnotherWidget_IsWrittenAfterEveryOtherEntry()
    {
        Point(Owner / 2, 0);
        Point(Owner / 2, Delay);

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads[^1].Rectangle, Is.EqualTo(_tooltip.Box));
            Assert.That(_list.Quads[^1].Tint, Is.EqualTo(Background));
            Assert.That(
                _tooltip.Box.Overlaps(_tree.RectangleOf(_under)),
                Is.True,
                "the tooltip covers part of the widget drawn under it");
            Assert.That(_list.GlyphRuns[^1].Tint, Is.EqualTo(Ink));
            Assert.That(_list.GlyphRuns[^1].X, Is.EqualTo(_tooltip.Box.X + Across));
            Assert.That(_list.GlyphRuns[^1].Y, Is.EqualTo(_tooltip.Box.Y + Down));
        });
    }

    [Test]
    public void WriteDrawList_AClosedTooltip_WritesNothingOfItsOwn()
    {
        Point(Owner / 2, 0);

        Draw();

        Assert.That(_list.Quads.Length, Is.EqualTo(2), "the two buttons' faces alone");
    }

    [Test]
    public void WriteDrawList_AnOpenTooltipBelongingToAWidgetInAScrollContainer_IsNotCutOffByIt()
    {
        var tree = new WidgetTree();
        tree.Restyle(Themes.Resolved(Styled));
        var scroll = tree.Add(
            WidgetTree.Root, tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Height = Owner });
        var button = AButton(tree, scroll);
        var tooltip = ANote();
        tree.Add(scroll, tree.KindFor(WidgetTree.Tooltip), default, tooltip);
        tooltip.Owner = tree.HandleOf(button);
        tree.LayOut(Screen, Screen);
        tree.ReportPointer(new PointerFrame(Owner / 2, 0));
        tree.ReportPointer(new PointerFrame(Owner / 2, 0) { AtMilliseconds = Delay });

        var list = new UiDrawList(new DrawQuad[8], new DrawGlyphRun[8], new LaidOutGlyph[64]);
        list.StartFrame(tree.RectangleOf(WidgetTree.Root));
        tree.WriteDrawList(list);

        Assert.Multiple(() =>
        {
            Assert.That(list.Quads[^1].Rectangle, Is.EqualTo(tooltip.Box), "the tooltip");
            Assert.That(
                list.Clips[list.Quads[^1].Clip],
                Is.EqualTo(tree.RectangleOf(WidgetTree.Root)),
                "under the frame's own area, not the container's");
        });
    }

    [Test]
    public void TooltipWidget_WithNoWidthToWrapAt_IsRefused()
    {
        Assert.That(
            () => new TooltipWidget(Note, new FixedAdvanceFontFace(), PixelSize, 0, default),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    private static int AButton(WidgetTree tree, int parent) =>
        tree.Add(
            parent,
            tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Width = Owner, Height = Owner },
            new ButtonWidget("go", new FixedAdvanceFontFace(), PixelSize));

    private static TooltipWidget ANote() =>
        new(Note, new FixedAdvanceFontFace(), PixelSize, WidestLine, new Padding(Across, Down, Across, Down));

    private void Point(int x, long at) =>
        _tree.ReportPointer(new PointerFrame(x, 0) { AtMilliseconds = at });

    private void Draw()
    {
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list);
    }
}
