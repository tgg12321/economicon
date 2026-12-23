// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a container does with the space its children do not ask for, or ask for more of than it has: it
/// hands the space left over to the children that grow, takes what it is short of back from the children
/// that shrink, keeps every child between its own minimum and maximum, and places what is left along and
/// across its axis by its alignment. Every rectangle here is computed by hand in the test.
/// </summary>
public class FlexibleLayoutTests
{
    private WidgetTree _tree = null!;
    private int _row;
    private int _column;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _row = _tree.KindFor(WidgetTree.Row);
        _column = _tree.KindFor(WidgetTree.Column);
    }

    [Test]
    public void LayOut_ARowWhoseChildrenGrowByDifferentWeights_SharesWhatIsLeftOverInProportionToThem()
    {
        // 100 wide, three children of 10 and two gaps of 4: 62 is left over. Of that, one third (20) and two
        // thirds (41) divide out and the odd unit goes to the earliest child that grows, so 31 and 51.
        var bar = _tree.Add(
            WidgetTree.Root, _row, new WidgetLayout { Width = 100, Height = 20, Gap = 4 });
        var oneShare = _tree.Add(bar, _row, new WidgetLayout { Width = 10, Grow = 1 });
        var twoShares = _tree.Add(bar, _row, new WidgetLayout { Width = 10, Grow = 2 });
        var fixedSize = _tree.Add(bar, _row, new WidgetLayout { Width = 10 });

        _tree.LayOut(200, 100);

        Assert.That(_tree.RectangleOf(oneShare), Is.EqualTo(new LaidOutRect(0, 0, 31, 20)));
        Assert.That(_tree.RectangleOf(twoShares), Is.EqualTo(new LaidOutRect(35, 0, 51, 20)));
        // 31 + 51 + 10 and the two gaps fill the row exactly: no unit of the leftover is lost or invented.
        Assert.That(_tree.RectangleOf(fixedSize), Is.EqualTo(new LaidOutRect(90, 0, 10, 20)));
    }

    [Test]
    public void LayOut_AColumnWhoseChildrenGrow_SharesWhatIsLeftOverDownwardsTheSameWay()
    {
        var panel = _tree.Add(WidgetTree.Root, _column, new WidgetLayout { Width = 40, Height = 100, Gap = 2 });
        var header = _tree.Add(panel, _row, new WidgetLayout { Height = 10 });
        var body = _tree.Add(panel, _row, new WidgetLayout { Height = 10, Grow = 1 });

        _tree.LayOut(200, 100);

        // 100 less two children of 10 and one gap of 2 leaves 78, all of which the one growing child takes.
        Assert.That(_tree.RectangleOf(header), Is.EqualTo(new LaidOutRect(0, 0, 40, 10)));
        Assert.That(_tree.RectangleOf(body), Is.EqualTo(new LaidOutRect(0, 12, 40, 88)));
    }

    [Test]
    public void LayOut_ARowWhoseChildrenAreTooWideAndShrink_TakesTheMissingSpaceBackInProportion()
    {
        // 61 wide against two children of 40: 19 too much. A quarter (4) and three quarters (14) divide out
        // and the odd unit comes off the earliest child that shrinks, so 35 and 26.
        var bar = _tree.Add(WidgetTree.Root, _row, new WidgetLayout { Width = 61, Height = 20 });
        var givesOne = _tree.Add(bar, _row, new WidgetLayout { Width = 40, Shrink = 1 });
        var givesThree = _tree.Add(bar, _row, new WidgetLayout { Width = 40, Shrink = 3 });

        _tree.LayOut(200, 100);

        Assert.That(_tree.RectangleOf(givesOne), Is.EqualTo(new LaidOutRect(0, 0, 35, 20)));
        Assert.That(_tree.RectangleOf(givesThree), Is.EqualTo(new LaidOutRect(35, 0, 26, 20)));
    }

    [Test]
    public void LayOut_ARowWhoseChildrenAllRefuseToShrink_KeepsTheirSizesAndOverflows()
    {
        var bar = _tree.Add(WidgetTree.Root, _row, new WidgetLayout { Width = 50, Height = 20 });
        var first = _tree.Add(bar, _row, new WidgetLayout { Width = 40 });
        var second = _tree.Add(bar, _row, new WidgetLayout { Width = 40 });

        _tree.LayOut(200, 100);

        Assert.That(_tree.RectangleOf(first), Is.EqualTo(new LaidOutRect(0, 0, 40, 20)));
        Assert.That(_tree.RectangleOf(second), Is.EqualTo(new LaidOutRect(40, 0, 40, 20)));

        // The second child reaches 30 past the row's right edge, which LaidOutRect allows: whoever draws it
        // clips.
        var rightEdge = _tree.RectangleOf(bar).X + _tree.RectangleOf(bar).Width;
        Assert.That(_tree.RectangleOf(second).X + _tree.RectangleOf(second).Width, Is.EqualTo(rightEdge + 30));
    }

    [Test]
    public void LayOut_AChildWithAMinimumAndAMaximum_IsClampedOnBothAxes()
    {
        var bar = _tree.Add(WidgetTree.Root, _row, new WidgetLayout { Width = 200, Height = 50 });
        var tooBig = _tree.Add(
            bar,
            _row,
            new WidgetLayout { Width = 300, Height = 80, MaximumWidth = 60, MaximumHeight = 30 });
        var tooSmall = _tree.Add(
            bar,
            _row,
            new WidgetLayout { Width = 5, Height = 5, MinimumWidth = 20, MinimumHeight = 10 });

        _tree.LayOut(400, 200);

        Assert.That(_tree.RectangleOf(tooBig), Is.EqualTo(new LaidOutRect(0, 0, 60, 30)));
        Assert.That(_tree.RectangleOf(tooSmall), Is.EqualTo(new LaidOutRect(60, 0, 20, 10)));
    }

    [Test]
    public void LayOut_AGrowingChildThatReachesItsMaximum_LeavesTheRestToShareTheSpaceItGivesUp()
    {
        // 100 wide, three children of 10 that each grow by one share. The first round gives 24, 23 and 23
        // (the odd unit to the earliest), the first child stops at 20, and its 14 unused units go round
        // again as 7 each.
        var bar = _tree.Add(WidgetTree.Root, _row, new WidgetLayout { Width = 100, Height = 20 });
        var capped = _tree.Add(bar, _row, new WidgetLayout { Width = 10, Grow = 1, MaximumWidth = 20 });
        var second = _tree.Add(bar, _row, new WidgetLayout { Width = 10, Grow = 1 });
        var third = _tree.Add(bar, _row, new WidgetLayout { Width = 10, Grow = 1 });

        _tree.LayOut(200, 100);

        Assert.That(_tree.RectangleOf(capped), Is.EqualTo(new LaidOutRect(0, 0, 20, 20)));
        Assert.That(_tree.RectangleOf(second), Is.EqualTo(new LaidOutRect(20, 0, 40, 20)));
        Assert.That(_tree.RectangleOf(third), Is.EqualTo(new LaidOutRect(60, 0, 40, 20)));
    }

    [Test]
    public void LayOut_AShrinkingChildThatReachesItsMinimum_LeavesTheRestToGiveUpWhatItCannot()
    {
        // 60 wide against two children of 40: 20 too much, 10 off each. The first stops at 35, so the 5 it
        // cannot give goes round again and comes off the second.
        var bar = _tree.Add(WidgetTree.Root, _row, new WidgetLayout { Width = 60, Height = 20 });
        var floored = _tree.Add(bar, _row, new WidgetLayout { Width = 40, Shrink = 1, MinimumWidth = 35 });
        var second = _tree.Add(bar, _row, new WidgetLayout { Width = 40, Shrink = 1 });

        _tree.LayOut(200, 100);

        Assert.That(_tree.RectangleOf(floored), Is.EqualTo(new LaidOutRect(0, 0, 35, 20)));
        Assert.That(_tree.RectangleOf(second), Is.EqualTo(new LaidOutRect(35, 0, 25, 20)));
    }

    [TestCase(MainAlignment.Start, 0)]
    [TestCase(MainAlignment.Centre, 25)]
    [TestCase(MainAlignment.End, 50)]
    public void LayOut_ARowAlignedAlongItsAxis_StartsItsChildrenWhereThatAlignmentSaysTo(
        MainAlignment alignment, int firstX)
    {
        // Two children of 20 with a gap of 10 take 50 of the row's 100, leaving 50 to place them in.
        var bar = _tree.Add(
            WidgetTree.Root,
            _row,
            new WidgetLayout { Width = 100, Height = 20, Gap = 10, MainAlignment = alignment });
        var first = _tree.Add(bar, _row, new WidgetLayout { Width = 20, Height = 5 });
        var second = _tree.Add(bar, _row, new WidgetLayout { Width = 20, Height = 5 });

        _tree.LayOut(200, 100);

        Assert.That(_tree.RectangleOf(first), Is.EqualTo(new LaidOutRect(firstX, 0, 20, 5)));
        Assert.That(_tree.RectangleOf(second), Is.EqualTo(new LaidOutRect(firstX + 30, 0, 20, 5)));
    }

    [TestCase(MainAlignment.Start, 0)]
    [TestCase(MainAlignment.Centre, 20)]
    [TestCase(MainAlignment.End, 41)]
    public void LayOut_AColumnAlignedAlongItsAxis_StartsItsChildrenWhereThatAlignmentSaysTo(
        MainAlignment alignment, int firstY)
    {
        // Two children of 20 and a gap of 1 take 41 of the column's 82, leaving 41: an odd number, so the
        // centre lands on a half unit and goes to the start side (20, not 21).
        var panel = _tree.Add(
            WidgetTree.Root,
            _column,
            new WidgetLayout { Width = 30, Height = 82, Gap = 1, MainAlignment = alignment });
        var first = _tree.Add(panel, _row, new WidgetLayout { Width = 10, Height = 20 });
        var second = _tree.Add(panel, _row, new WidgetLayout { Width = 10, Height = 20 });

        _tree.LayOut(200, 100);

        Assert.That(_tree.RectangleOf(first), Is.EqualTo(new LaidOutRect(0, firstY, 10, 20)));
        Assert.That(_tree.RectangleOf(second), Is.EqualTo(new LaidOutRect(0, firstY + 21, 10, 20)));
    }

    [TestCase(CrossAlignment.Start, 0, 10)]
    [TestCase(CrossAlignment.Centre, 5, 10)]
    [TestCase(CrossAlignment.End, 11, 10)]
    [TestCase(CrossAlignment.Stretch, 0, 21)]
    public void LayOut_ARowAlignedAcrossItsAxis_PlacesEachChildWhereThatAlignmentSaysTo(
        CrossAlignment alignment, int y, int height)
    {
        // The row is 21 high. A child of 10 centred leaves 11 to split, which lands on a half unit and goes
        // to the start side (5, not 6). A stretched child has no height of its own and takes the row's.
        var bar = _tree.Add(
            WidgetTree.Root,
            _row,
            new WidgetLayout { Width = 100, Height = 21, CrossAlignment = alignment });
        var child = _tree.Add(
            bar,
            _row,
            new WidgetLayout { Width = 20, Height = alignment == CrossAlignment.Stretch ? 0 : 10 });

        _tree.LayOut(200, 100);

        Assert.That(_tree.RectangleOf(child), Is.EqualTo(new LaidOutRect(0, y, 20, height)));
    }

    [TestCase(CrossAlignment.Start, 0, 10)]
    [TestCase(CrossAlignment.Centre, 5, 10)]
    [TestCase(CrossAlignment.End, 11, 10)]
    [TestCase(CrossAlignment.Stretch, 0, 21)]
    public void LayOut_AColumnAlignedAcrossItsAxis_PlacesEachChildWhereThatAlignmentSaysTo(
        CrossAlignment alignment, int x, int width)
    {
        var panel = _tree.Add(
            WidgetTree.Root,
            _column,
            new WidgetLayout { Width = 21, Height = 100, CrossAlignment = alignment });
        var child = _tree.Add(
            panel,
            _row,
            new WidgetLayout { Width = alignment == CrossAlignment.Stretch ? 0 : 10, Height = 20 });

        _tree.LayOut(200, 100);

        Assert.That(_tree.RectangleOf(child), Is.EqualTo(new LaidOutRect(x, 0, width, 20)));
    }

    [Test]
    public void LayOut_AStretchedChildWithAMaximum_StopsAtItRatherThanFillingTheContainer()
    {
        var bar = _tree.Add(WidgetTree.Root, _row, new WidgetLayout { Width = 100, Height = 40 });
        var child = _tree.Add(bar, _row, new WidgetLayout { Width = 20, MaximumHeight = 15 });

        _tree.LayOut(200, 100);

        Assert.That(_tree.RectangleOf(child), Is.EqualTo(new LaidOutRect(0, 0, 20, 15)));
    }

    [Test]
    public void LayOut_AWidgetWhoseMinimumWidthIsAboveItsMaximum_ThrowsNamingTheWidgetAndBothNumbers()
    {
        var impossible = _tree.Add(
            WidgetTree.Root, _row, new WidgetLayout { MinimumWidth = 40, MaximumWidth = 20 });

        var thrown = Assert.Throws<InvalidOperationException>(() => _tree.LayOut(200, 100));

        Assert.That(thrown!.Message, Does.Contain($"Widget {impossible}"));
        Assert.That(thrown.Message, Does.Contain("40"));
        Assert.That(thrown.Message, Does.Contain("20"));
        Assert.That(thrown.Message, Does.Contain("width"));
    }

    [Test]
    public void LayOut_AWidgetWhoseMinimumHeightIsAboveItsMaximum_ThrowsNamingTheWidgetAndBothNumbers()
    {
        var impossible = _tree.Add(
            WidgetTree.Root, _row, new WidgetLayout { MinimumHeight = 30, MaximumHeight = 12 });

        var thrown = Assert.Throws<InvalidOperationException>(() => _tree.LayOut(200, 100));

        Assert.That(thrown!.Message, Does.Contain($"Widget {impossible}"));
        Assert.That(thrown.Message, Does.Contain("30"));
        Assert.That(thrown.Message, Does.Contain("12"));
        Assert.That(thrown.Message, Does.Contain("height"));
    }

    [Test]
    public void LayOut_AWidgetWithAMinimumAndNoMaximum_IsNotTakenForAnImpossibleOne()
    {
        // A maximum of zero is no maximum at all, so a minimum above it is the ordinary case, not a clash.
        var bar = _tree.Add(
            WidgetTree.Root,
            _row,
            new WidgetLayout { Width = 100, Height = 50, CrossAlignment = CrossAlignment.Start });
        var child = _tree.Add(bar, _row, new WidgetLayout { MinimumWidth = 40, MinimumHeight = 30 });

        _tree.LayOut(200, 100);

        Assert.That(_tree.RectangleOf(child), Is.EqualTo(new LaidOutRect(0, 0, 40, 30)));
    }
}
