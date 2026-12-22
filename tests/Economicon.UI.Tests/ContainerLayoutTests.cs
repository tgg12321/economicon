// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Rows and columns: each places its children along its own axis, inside its padding, a gap apart, and the
/// whole tree is laid out by walking the flat array with an explicit stack rather than a call per widget.
/// </summary>
public class ContainerLayoutTests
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
    public void LayOut_ARowInAColumnInARow_PlacesEveryRectangleWhereItsContainerPutsIt()
    {
        // The root is a column: its one child takes the whole screen. Under it a row holds a column and a
        // leaf; the column holds two leaves of its own. Each container has its own padding and gap.
        var outer = _tree.Add(
            WidgetTree.Root,
            _row,
            new WidgetLayout { Width = 180, Height = 60, Padding = new Padding(5, 4, 3, 2), Gap = 7 });
        var inner = _tree.Add(
            outer,
            _column,
            new WidgetLayout { Width = 50, Height = 40, Padding = new Padding(2, 2, 2, 2), Gap = 3 });
        var besideIt = _tree.Add(outer, _row, new WidgetLayout { Width = 20, Height = 10 });
        var first = _tree.Add(inner, _row, new WidgetLayout { Width = 10, Height = 5 });
        var second = _tree.Add(inner, _row, new WidgetLayout { Width = 10, Height = 5 });

        _tree.LayOut(200, 100);

        Assert.That(_tree.RectangleOf(WidgetTree.Root), Is.EqualTo(new LaidOutRect(0, 0, 200, 100)));
        Assert.That(_tree.RectangleOf(outer), Is.EqualTo(new LaidOutRect(0, 0, 180, 60)));

        // The row starts its children at its own top left plus its padding, and advances by width plus gap.
        Assert.That(_tree.RectangleOf(inner), Is.EqualTo(new LaidOutRect(5, 4, 50, 40)));
        Assert.That(_tree.RectangleOf(besideIt), Is.EqualTo(new LaidOutRect(5 + 50 + 7, 4, 20, 10)));

        // The column inside it advances downwards by height plus its own, different gap.
        Assert.That(_tree.RectangleOf(first), Is.EqualTo(new LaidOutRect(5 + 2, 4 + 2, 10, 5)));
        Assert.That(_tree.RectangleOf(second), Is.EqualTo(new LaidOutRect(5 + 2, 4 + 2 + 5 + 3, 10, 5)));
    }

    [Test]
    public void LayOut_AChildWithNoSizeOfItsOwn_StretchesAcrossItsContainerAndGrowsAlongIt()
    {
        // Across the axis a child with no size of its own is stretched to the content box; along it, it has
        // nothing until it grows, which is what a widget filling a screen asks for.
        var outer = _tree.Add(
            WidgetTree.Root, _column, new WidgetLayout { Grow = 1, Padding = new Padding(3, 1, 4, 2) });
        var inside = _tree.Add(outer, _row, new WidgetLayout { Grow = 1 });

        _tree.LayOut(80, 50);

        Assert.That(_tree.RectangleOf(outer), Is.EqualTo(new LaidOutRect(0, 0, 80, 50)));
        Assert.That(_tree.RectangleOf(inside), Is.EqualTo(new LaidOutRect(3, 1, 80 - 3 - 4, 50 - 1 - 2)));
    }

    [Test]
    public void LayOut_AChildWithNoSizeOfItsOwnThatDoesNotGrow_HasNoSizeAlongItsContainersAxis()
    {
        var outer = _tree.Add(WidgetTree.Root, _column, new WidgetLayout { Grow = 1 });
        var inside = _tree.Add(outer, _row, default);

        _tree.LayOut(80, 50);

        Assert.That(_tree.RectangleOf(inside), Is.EqualTo(new LaidOutRect(0, 0, 80, 0)));
    }

    [Test]
    public void LayOut_AContainerSmallerThanItsOwnPadding_LeavesItsContentBoxEmptyRatherThanNegative()
    {
        var narrow = _tree.Add(
            WidgetTree.Root,
            _column,
            new WidgetLayout { Width = 4, Height = 4, Padding = new Padding(3, 3, 3, 3) });
        var inside = _tree.Add(narrow, _row, new WidgetLayout { Grow = 1 });

        _tree.LayOut(80, 50);

        Assert.That(_tree.RectangleOf(inside), Is.EqualTo(new LaidOutRect(3, 3, 0, 0)));
    }

    [Test]
    public void LayOut_AnEmptyContainer_IsItsOwnRectangleAndNothingMore()
    {
        var empty = _tree.Add(
            WidgetTree.Root,
            _row,
            new WidgetLayout { Width = 30, Height = 20, Padding = new Padding(5, 5, 5, 5), Gap = 4 });

        _tree.LayOut(80, 50);

        Assert.That(_tree.ChildCountOf(empty), Is.Zero);
        Assert.That(_tree.RectangleOf(empty), Is.EqualTo(new LaidOutRect(0, 0, 30, 20)));
        Assert.That(_tree.Count, Is.EqualTo(2));
    }

    [Test]
    public void LayOut_AThousandContainersInsideOneAnother_FinishesAndPlacesTheDeepestOne()
    {
        const int depth = 1000;
        var parent = WidgetTree.Root;
        for (var level = 0; level < depth; level++)
        {
            parent = _tree.Add(
                parent,
                level % 2 == 0 ? _column : _row,
                new WidgetLayout { Grow = 1, Padding = new Padding(1, 1, 1, 1) });
        }

        _tree.LayOut(3000, 3000);

        // Each level sits one pixel inside its parent on every side, so the deepest one is 999 in from each
        // edge. Reaching it at all is the point: a call per widget would have overflowed the stack.
        Assert.That(_tree.Count, Is.EqualTo(depth + 1));
        Assert.That(_tree.RectangleOf(parent), Is.EqualTo(new LaidOutRect(999, 999, 3000 - 1998, 3000 - 1998)));
    }

    [Test]
    public void LayOut_ATreeLaidOutTwice_PlacesEveryWidgetWhereItWasTheFirstTime()
    {
        var outer = _tree.Add(WidgetTree.Root, _row, new WidgetLayout { Width = 60, Height = 20, Gap = 2 });
        var child = _tree.Add(outer, _column, new WidgetLayout { Width = 10, Height = 10 });

        _tree.LayOut(80, 50);
        var first = _tree.RectangleOf(child);
        _tree.LayOut(80, 50);

        Assert.That(_tree.RectangleOf(child), Is.EqualTo(first));
    }

    [Test]
    public void LayOut_AWiderScreen_PlacesTheWidgetsThatFollowTheScreen()
    {
        var fills = _tree.Add(WidgetTree.Root, _row, new WidgetLayout { Grow = 1 });

        _tree.LayOut(80, 50);
        _tree.LayOut(120, 40);

        Assert.That(_tree.RectangleOf(fills), Is.EqualTo(new LaidOutRect(0, 0, 120, 40)));
    }

    [Test]
    public void LayOut_AKindOfWidgetAModAdded_LaysItOutAsALeaf()
    {
        var gauge = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(new NamespacedId("testmod:gauge")),
            new WidgetLayout { Width = 12, Height = 6 });

        _tree.LayOut(80, 50);

        Assert.That(_tree.RectangleOf(gauge), Is.EqualTo(new LaidOutRect(0, 0, 12, 6)));
    }
}
