// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A scroll container: three rows of 20 units in a container 40 high, so the content runs 20 units past it.
/// </summary>
[TestFixture]
internal sealed class ScrollContainerTests
{
    private const int Screen = 100;
    private const int ContainerHeight = 40;
    private const int RowHeight = 20;
    private const int Rows = 3;
    private const int FurthestOffset = (Rows * RowHeight) - ContainerHeight;

    private static readonly Rgba Ink = new(10, 20, 30, 255);

    private WidgetTree _tree = null!;
    private int _scroll;
    private int _firstRow;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _scroll = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Height = ContainerHeight });
        for (var row = 0; row < Rows; row++)
        {
            var added = _tree.Add(_scroll, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = RowHeight });
            if (row == 0)
            {
                _firstRow = added;
            }
        }
    }

    [Test]
    public void ScrollOffsetOf_AContainerNothingHasScrolled_IsAtItsTop()
    {
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.ScrollOffsetOf(_scroll), Is.Zero);
        Assert.That(_tree.RectangleOf(_firstRow), Is.EqualTo(new LaidOutRect(0, 0, Screen, RowHeight)));
    }

    [Test]
    public void ScrollTo_AnOffsetTheContentReaches_MovesEveryRowUpByIt()
    {
        _tree.ScrollTo(_scroll, 15);
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.ScrollOffsetOf(_scroll), Is.EqualTo(15));
        Assert.That(_tree.RectangleOf(_firstRow), Is.EqualTo(new LaidOutRect(0, -15, Screen, RowHeight)));
        Assert.That(_tree.RectangleOf(_firstRow + 2), Is.EqualTo(new LaidOutRect(0, 25, Screen, RowHeight)));
    }

    [Test]
    public void ScrollTo_FurtherThanTheContentRuns_StopsWithTheLastRowAtTheBottom()
    {
        _tree.ScrollTo(_scroll, 1000);
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.ScrollOffsetOf(_scroll), Is.EqualTo(FurthestOffset));
        Assert.That(
            _tree.RectangleOf(_firstRow + Rows - 1),
            Is.EqualTo(new LaidOutRect(0, ContainerHeight - RowHeight, Screen, RowHeight)));
    }

    [Test]
    public void ScrollTo_AboveTheFirstRow_StopsAtTheTop()
    {
        _tree.ScrollTo(_scroll, -1000);
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.ScrollOffsetOf(_scroll), Is.Zero);
        Assert.That(_tree.RectangleOf(_firstRow), Is.EqualTo(new LaidOutRect(0, 0, Screen, RowHeight)));
    }

    [Test]
    public void LayOut_AContainerScrolledToTheBottomAndThenGrownPastItsContent_ScrollsBackToItsTop()
    {
        _tree.ScrollTo(_scroll, FurthestOffset);
        _tree.LayOut(Screen, Screen);

        _tree.SetLayout(_scroll, new WidgetLayout { Height = Rows * RowHeight * 2 });
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.ScrollOffsetOf(_scroll), Is.Zero);
        Assert.That(_tree.RectangleOf(_firstRow), Is.EqualTo(new LaidOutRect(0, 0, Screen, RowHeight)));
    }

    [Test]
    public void ScrollByWheel_TurnedTowardsThePlayer_MovesTheContentOnByOneStepForEachNotch()
    {
        _tree.ScrollByWheel(_scroll, -2, 5);
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.ScrollOffsetOf(_scroll), Is.EqualTo(10));
    }

    [Test]
    public void ScrollByWheel_TurnedAwayFromThePlayer_MovesTheContentBackByOneStepForEachNotch()
    {
        _tree.ScrollTo(_scroll, FurthestOffset);
        _tree.ScrollByWheel(_scroll, 1, 5);
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.ScrollOffsetOf(_scroll), Is.EqualTo(FurthestOffset - 5));
    }

    [Test]
    public void ScrollByWheel_TurnedPastTheEndOfTheContent_StopsAtTheLastRow()
    {
        _tree.ScrollByWheel(_scroll, -100, 5);
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.ScrollOffsetOf(_scroll), Is.EqualTo(FurthestOffset));
    }

    [Test]
    public void ClipOf_AWidgetUnderNoScrollContainer_IsTheWholeScreen()
    {
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.ClipOf(WidgetTree.Root), Is.EqualTo(new LaidOutRect(0, 0, Screen, Screen)));
    }

    [Test]
    public void ClipOf_AWidgetInAScrollContainer_IsTheContainerItIsIn()
    {
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.ClipOf(_firstRow), Is.EqualTo(new LaidOutRect(0, 0, Screen, ContainerHeight)));
    }

    [Test]
    public void ClipOf_AScrollContainerInsideAnother_IsTheTwoOfThemIntersected()
    {
        var tree = new WidgetTree();
        var outer = tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Scroll),
            new WidgetLayout { Height = ContainerHeight, Padding = new Padding { Left = 10, Bottom = 5 } });
        var inner = tree.Add(outer, tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Height = Screen });
        var row = tree.Add(inner, tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = RowHeight });
        tree.LayOut(Screen, Screen);

        // The inner container asks for 100 high inside a container 40 high whose padding keeps 10 units
        // off the left and 5 off the bottom, so the clip is that content box and the inner box over it.
        Assert.That(tree.RectangleOf(inner), Is.EqualTo(new LaidOutRect(10, 0, Screen - 10, Screen)));
        Assert.That(tree.ClipOf(row), Is.EqualTo(new LaidOutRect(10, 0, Screen - 10, ContainerHeight - 5)));
    }

    [Test]
    public void AddQuad_UnderTheClipOfARowInTwoNestedContainers_WritesOnlyWhatTheIntersectionHolds()
    {
        var tree = new WidgetTree();
        var outer = tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Scroll),
            new WidgetLayout { Height = ContainerHeight, Padding = new Padding { Left = 10, Bottom = 5 } });
        var inner = tree.Add(outer, tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Height = Screen });
        var row = tree.Add(inner, tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = RowHeight });
        tree.LayOut(Screen, Screen);
        var list = new UiDrawList(new DrawQuad[4], new DrawGlyphRun[1], new LaidOutGlyph[1]);
        list.StartFrame(tree.RectangleOf(WidgetTree.Root));
        var inside = new LaidOutRect(10, 0, 20, 20);

        list.ClipTo(tree.ClipOf(row));
        list.AddQuad(inside, Ink);
        list.AddQuad(new LaidOutRect(0, 0, 5, 5), Ink);
        list.AddQuad(new LaidOutRect(10, ContainerHeight, 20, 20), Ink);

        // Only the first quad is in both containers: the second is left of the outer container's padding and
        // the third is below the part of the inner container the outer one leaves visible.
        Assert.That(list.Quads.ToArray(), Is.EqualTo(new[] { new DrawQuad(inside, Ink, 1, UiDrawList.NoTexture, UiDrawList.TheScreen) }));
    }

    [Test]
    public void Add_AScrollContainerWithStateOfItsOwn_IsRefused()
    {
        var kind = _tree.KindFor(WidgetTree.Scroll);

        Assert.That(
            () => _tree.Add(WidgetTree.Root, kind, default, new object()),
            Throws.ArgumentException.With.Message.Contains("keeps no state of its own"));
    }
}
