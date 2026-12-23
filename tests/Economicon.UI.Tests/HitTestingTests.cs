// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Hit testing over a screen of 40 by 40 units holding four leaves of 20 by 20, two rows of two, so that
/// every leaf shares an edge with two others.
/// </summary>
[TestFixture]
internal sealed class HitTestingTests
{
    private const int Screen = 40;
    private const int Half = Screen / 2;
    private const int Tall = 100;
    private const int TopLeft = 0;
    private const int TopRight = 1;
    private const int BottomLeft = 2;
    private const int BottomRight = 3;

    private WidgetTree _tree = null!;
    private int[] _leaves = null!;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        var row = _tree.KindFor(WidgetTree.Row);
        var topRow = _tree.Add(WidgetTree.Root, row, new WidgetLayout { Height = Half });
        var bottomRow = _tree.Add(WidgetTree.Root, row, new WidgetLayout { Height = Half });
        var cell = new WidgetLayout { Width = Half };
        _leaves =
        [
            _tree.Add(topRow, row, cell),
            _tree.Add(topRow, row, cell),
            _tree.Add(bottomRow, row, cell),
            _tree.Add(bottomRow, row, cell),
        ];
        _tree.LayOut(Screen, Screen);
    }

    [TestCase(0, 0, TopLeft)]
    [TestCase(19, 19, TopLeft)]
    [TestCase(20, 0, TopRight)]
    [TestCase(39, 19, TopRight)]
    [TestCase(0, 20, BottomLeft)]
    [TestCase(20, 20, BottomRight)]
    [TestCase(39, 39, BottomRight)]
    public void WidgetUnder_APointInsideTheTree_IsTheLeafHoldingIt(int x, int y, int leaf) =>
        Assert.That(_tree.WidgetUnder(x, y), Is.EqualTo(_leaves[leaf]));

    [TestCase(Screen, 0)]
    [TestCase(0, Screen)]
    [TestCase(-1, 0)]
    [TestCase(0, -1)]
    public void WidgetUnder_APointOutsideTheTree_IsNoWidget(int x, int y) =>
        Assert.That(_tree.WidgetUnder(x, y), Is.EqualTo(WidgetTree.NoWidget));

    [Test]
    public void WidgetUnder_EveryPointOnAnEdgeTwoLeavesShare_IsClaimedByTheLeafStartingThere()
    {
        Assert.Multiple(() =>
        {
            for (var along = 0; along < Screen; along++)
            {
                var down = along < Half ? TopRight : BottomRight;
                Assert.That(_tree.WidgetUnder(Half, along), Is.EqualTo(_leaves[down]), $"down the edge at {along}");

                var across = along < Half ? BottomLeft : BottomRight;
                Assert.That(_tree.WidgetUnder(along, Half), Is.EqualTo(_leaves[across]), $"across the edge at {along}");
            }
        });
    }

    [Test]
    public void WidgetUnder_APointInAContainersPadding_IsTheContainer()
    {
        var tree = new WidgetTree();
        var panel = tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Column),
            new WidgetLayout { Height = Screen, Padding = new Padding { Left = 10, Top = 5 } });
        var inside = tree.Add(panel, tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = 10 });
        tree.LayOut(Screen, Screen);

        Assert.That(tree.WidgetUnder(5, 20), Is.EqualTo(panel));
        Assert.That(tree.WidgetUnder(12, 7), Is.EqualTo(inside));
    }

    [Test]
    public void WidgetUnder_APointOverContentAScrollContainerClipsAway_IsTheContainer()
    {
        var tree = new WidgetTree();
        var scroll = tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Scroll),
            new WidgetLayout { Height = Screen, Padding = new Padding { Bottom = 10 } });
        var first = tree.Add(scroll, tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = 20 });
        tree.Add(scroll, tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = 20 });
        tree.LayOut(Screen, Screen);

        // The second row runs from 20 to 40, but the container keeps its last 10 units for itself.
        Assert.That(tree.WidgetUnder(5, 10), Is.EqualTo(first));
        Assert.That(tree.WidgetUnder(5, 25), Is.EqualTo(first + 1));
        Assert.That(tree.WidgetUnder(5, 35), Is.EqualTo(scroll));
    }

    [Test]
    public void WidgetUnder_ContentOverflowingAContainerThatDoesNotScroll_IsTheContentUnderThePoint()
    {
        var tree = new WidgetTree();
        var column = tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Column), new WidgetLayout { Height = Half });
        var row = tree.Add(column, tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = 60 });
        tree.LayOut(Screen, Tall);

        // Nothing clips the row down to its container, so all 60 units of it are drawn and all 60 are hit.
        Assert.That(tree.RectangleOf(row), Is.EqualTo(new LaidOutRect(0, 0, Screen, 60)));
        Assert.That(tree.ClipOf(row), Is.EqualTo(new LaidOutRect(0, 0, Screen, Tall)));
        Assert.That(tree.WidgetUnder(5, 40), Is.EqualTo(row));
    }

    [Test]
    public void WidgetUnder_APixelALaterChildCoversContentOfAnEarlierOneAt_IsTheLaterChild()
    {
        var tree = new WidgetTree();
        var column = tree.KindFor(WidgetTree.Column);
        var first = tree.Add(WidgetTree.Root, column, new WidgetLayout { Height = 10 });
        var second = tree.Add(WidgetTree.Root, column, new WidgetLayout { Height = 10 });
        var overflowing = tree.Add(first, tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = 40 });
        tree.LayOut(Screen, Screen);

        // The first child is 10 high and holds a row of 40 that nothing clips, so the row reaches under the
        // second child, which is drawn after it and so covers it.
        Assert.That(tree.RectangleOf(overflowing), Is.EqualTo(new LaidOutRect(0, 0, Screen, 40)));
        Assert.That(tree.RectangleOf(second), Is.EqualTo(new LaidOutRect(0, 10, Screen, 10)));
        Assert.That(tree.WidgetUnder(5, 5), Is.EqualTo(overflowing), "above the second child");
        Assert.That(tree.WidgetUnder(5, 15), Is.EqualTo(second), "where the two meet");
    }

    [Test]
    public void WidgetUnder_APointInTheOuterButNotTheInnerOfTwoNestedClips_IsTheOuterWidget()
    {
        var tree = new WidgetTree();
        var scroll = tree.KindFor(WidgetTree.Scroll);
        var outer = tree.Add(WidgetTree.Root, scroll, new WidgetLayout { Height = Half });
        var inner = tree.Add(outer, scroll, new WidgetLayout { Width = 10, Height = Screen });
        var row = tree.Add(inner, tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = 5 });
        tree.LayOut(Screen, Screen);

        // The inner container is 10 wide inside an outer one 40 wide and 20 high, and asks to be 40 high.
        Assert.That(tree.ClipOf(row), Is.EqualTo(new LaidOutRect(0, 0, 10, Half)));
        Assert.That(tree.WidgetUnder(5, 2), Is.EqualTo(row));
        Assert.That(tree.WidgetUnder(20, 2), Is.EqualTo(outer), "in the outer clip, outside the inner one");
        Assert.That(tree.WidgetUnder(5, 25), Is.EqualTo(WidgetTree.Root), "below the outer clip altogether");
    }

    // The layout is in whole logical units and the scale turns each edge into pixels once, so the same point
    // in pixels lands on the same widget however far the player has scaled the interface up.
    [TestCase(1, 1, Half)]
    [TestCase(4, 3, 15)]
    [TestCase(2, 1, 10)]
    public void WidgetUnder_ThePixelWhereTwoRowsMeet_IsTheLowerRowAtEveryScale(
        int numerator, int denominator, int rowHeight)
    {
        var tree = new WidgetTree();
        var row = tree.KindFor(WidgetTree.Row);
        var upper = tree.Add(WidgetTree.Root, row, new WidgetLayout { Height = rowHeight });
        var lower = tree.Add(WidgetTree.Root, row, new WidgetLayout { Height = rowHeight });
        tree.LayOut(Screen, Screen, UiScale.OfRatio(numerator, denominator));

        Assert.That(tree.WidgetUnder(5, Half - 1), Is.EqualTo(upper));
        Assert.That(tree.WidgetUnder(5, Half), Is.EqualTo(lower));
    }

    [Test]
    public void WidgetUnder_ATreeNothingHasLaidOut_IsRefused() =>
        Assert.That(() => new WidgetTree().WidgetUnder(0, 0), Throws.InvalidOperationException);
}
