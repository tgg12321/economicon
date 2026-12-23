// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The cached layout: a second layout of a tree nothing changed in lays nothing out again, and one change
/// reaches only the widget, the container that has to place it again and the siblings that container moves.
/// </summary>
public class LayoutCacheTests
{
    private WidgetTree _tree = null!;
    private int _row;
    private int _column;

    // A screen four levels deep under the root: a header row of two leaves over a body row holding a sidebar
    // column of three leaves beside a main column of two.
    private int _header;
    private int _title;
    private int _clock;
    private int _body;
    private int _sidebar;
    private int _label;
    private int _value;
    private int _note;
    private int _main;
    private int _chart;
    private int _footer;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _row = _tree.KindFor(WidgetTree.Row);
        _column = _tree.KindFor(WidgetTree.Column);

        _header = _tree.Add(WidgetTree.Root, _row, new WidgetLayout { Height = 40, Gap = 4 });
        _body = _tree.Add(WidgetTree.Root, _row, new WidgetLayout { Grow = 1, Gap = 6 });
        _title = _tree.Add(_header, _row, new WidgetLayout { Width = 100, Height = 20 });
        _clock = _tree.Add(_header, _row, new WidgetLayout { Width = 60 });
        _sidebar = _tree.Add(_body, _column, new WidgetLayout { Width = 120, Gap = 2 });
        _main = _tree.Add(_body, _column, new WidgetLayout { Grow = 1, Gap = 2 });
        _label = _tree.Add(_sidebar, _row, new WidgetLayout { Height = 20 });
        _value = _tree.Add(_sidebar, _row, new WidgetLayout { Height = 20 });
        _note = _tree.Add(_sidebar, _row, new WidgetLayout { Height = 20 });
        _chart = _tree.Add(_main, _row, new WidgetLayout { Grow = 1 });
        _footer = _tree.Add(_main, _row, new WidgetLayout { Height = 16 });
    }

    [Test]
    public void LayOut_TheFirstLayout_LaysEveryWidgetOut()
    {
        _tree.LayOut(400, 300);

        Assert.That(_tree.WidgetsLaidOutAgain, Is.EqualTo(_tree.Count));
        Assert.That(_tree.WasLaidOutAgain(_value), Is.True);
    }

    [Test]
    public void LayOut_ATreeNothingChangedIn_LaysNothingOutAgain()
    {
        _tree.LayOut(400, 300);

        _tree.LayOut(400, 300);

        Assert.That(_tree.WidgetsLaidOutAgain, Is.Zero);
        for (var widget = 0; widget < _tree.Count; widget++)
        {
            Assert.That(_tree.WasLaidOutAgain(widget), Is.False, $"Widget {widget} was laid out again.");
        }
    }

    [Test]
    public void LayOut_ATreeNothingChangedIn_KeepsEveryRectangleItHad()
    {
        _tree.LayOut(400, 300);
        var before = new LaidOutRect[_tree.Count];
        for (var widget = 0; widget < _tree.Count; widget++)
        {
            before[widget] = _tree.RectangleOf(widget);
        }

        _tree.LayOut(400, 300);

        for (var widget = 0; widget < _tree.Count; widget++)
        {
            Assert.That(_tree.RectangleOf(widget), Is.EqualTo(before[widget]), $"Widget {widget} moved.");
        }
    }

    [Test]
    public void LayOut_AfterOneWidgetAsksForAnotherSize_LaysOutOnlyItsContainerAndWhatThatContainerMoves()
    {
        _tree.LayOut(400, 300);

        // The middle of the sidebar's three rows now wants to be taller: the sidebar has to place its rows
        // again, which moves the row below it. Nothing above the sidebar changes size, because a container's
        // size comes from its own layout and never from its children.
        _tree.SetLayout(_value, new WidgetLayout { Height = 30 });
        _tree.LayOut(400, 300);

        Assert.That(_tree.WidgetsLaidOutAgain, Is.EqualTo(3));
        Assert.Multiple(() =>
        {
            Assert.That(_tree.WasLaidOutAgain(_sidebar), Is.True, "the container that places it");
            Assert.That(_tree.WasLaidOutAgain(_value), Is.True, "the widget that changed");
            Assert.That(_tree.WasLaidOutAgain(_note), Is.True, "the sibling it moves");

            Assert.That(_tree.WasLaidOutAgain(WidgetTree.Root), Is.False, "the root");
            Assert.That(_tree.WasLaidOutAgain(_header), Is.False, "the header");
            Assert.That(_tree.WasLaidOutAgain(_title), Is.False, "the title");
            Assert.That(_tree.WasLaidOutAgain(_clock), Is.False, "the clock");
            Assert.That(_tree.WasLaidOutAgain(_body), Is.False, "the body");
            Assert.That(_tree.WasLaidOutAgain(_label), Is.False, "the sibling above it, which does not move");
            Assert.That(_tree.WasLaidOutAgain(_main), Is.False, "the column beside it");
            Assert.That(_tree.WasLaidOutAgain(_chart), Is.False, "a widget in that column");
            Assert.That(_tree.WasLaidOutAgain(_footer), Is.False, "the other widget in that column");
        });

        Assert.That(_tree.RectangleOf(_value).Height, Is.EqualTo(30));
        Assert.That(_tree.RectangleOf(_note).Y, Is.EqualTo(_tree.RectangleOf(_value).Y + 30 + 2));
    }

    [Test]
    public void LayOut_AfterAContainerMoves_LaysOutTheWidgetsItCarriesWithIt()
    {
        _tree.LayOut(400, 300);

        // The header is taller, so the body below it moves. Everything the body carries moves with it.
        _tree.SetLayout(_header, new WidgetLayout { Height = 60, Gap = 4 });
        _tree.LayOut(400, 300);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.WasLaidOutAgain(_header), Is.True, "the header");
            Assert.That(_tree.WasLaidOutAgain(_body), Is.True, "the body, which moves down");
            Assert.That(_tree.WasLaidOutAgain(_sidebar), Is.True, "the sidebar, which moves with the body");
            Assert.That(_tree.WasLaidOutAgain(_value), Is.True, "a row of the sidebar, which moves with it");
            Assert.That(_tree.WasLaidOutAgain(_clock), Is.True, "a header leaf stretched to its new height");
            Assert.That(_tree.WasLaidOutAgain(_title), Is.False, "a header leaf of a stated size, which stays");
        });
    }

    [Test]
    public void LayOut_AfterAChangeThatLeavesTheWidgetsSizeAlone_StopsAtTheWidget()
    {
        _tree.LayOut(400, 300);

        // What the widget shows changed, not how big it is: nothing around it has to be placed again.
        _tree.ReportChanged(_value);
        _tree.LayOut(400, 300);

        Assert.That(_tree.WidgetsLaidOutAgain, Is.EqualTo(1));
        Assert.That(_tree.WasLaidOutAgain(_value), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(_tree.WasLaidOutAgain(_sidebar), Is.False, "its container");
            Assert.That(_tree.WasLaidOutAgain(_note), Is.False, "the sibling below it");
            Assert.That(_tree.WasLaidOutAgain(WidgetTree.Root), Is.False, "the root");
        });
    }

    [Test]
    public void LayOut_AfterASizeAskedForThatComesOutTheSame_StopsAtTheWidget()
    {
        _tree.LayOut(400, 300);

        // Padding changes what the widget does with its own children, not the box its container gives it.
        _tree.SetLayout(_value, new WidgetLayout { Height = 20, Padding = new Padding(3, 3, 3, 3) });
        _tree.LayOut(400, 300);

        Assert.That(_tree.WidgetsLaidOutAgain, Is.EqualTo(1));
        Assert.That(_tree.WasLaidOutAgain(_value), Is.True);
    }

    [Test]
    public void LayOut_ATargetOfAnotherSize_LaysOutOnlyTheWidgetsThatSizeMoves()
    {
        _tree.LayOut(400, 300);

        _tree.LayOut(800, 300);

        // Everything that stretches across the screen is wider; a widget of a stated size keeps its box.
        Assert.Multiple(() =>
        {
            Assert.That(_tree.WasLaidOutAgain(WidgetTree.Root), Is.True, "the root");
            Assert.That(_tree.WasLaidOutAgain(_header), Is.True, "the header, which stretches");
            Assert.That(_tree.WasLaidOutAgain(_body), Is.True, "the body, which stretches");
            Assert.That(_tree.WasLaidOutAgain(_main), Is.True, "the column that grows");
            Assert.That(_tree.WasLaidOutAgain(_chart), Is.True, "a widget that stretches in it");
            Assert.That(_tree.WasLaidOutAgain(_footer), Is.True, "the other widget in it");

            Assert.That(_tree.WasLaidOutAgain(_title), Is.False, "a leaf of a stated size");
            Assert.That(_tree.WasLaidOutAgain(_clock), Is.False, "a leaf as wide as it was");
            Assert.That(_tree.WasLaidOutAgain(_sidebar), Is.False, "the sidebar, which is as wide as it was");
            Assert.That(_tree.WasLaidOutAgain(_value), Is.False, "a row of the sidebar");
        });
        Assert.That(_tree.WidgetsLaidOutAgain, Is.EqualTo(6));
        Assert.That(_tree.RectangleOf(_header).Width, Is.EqualTo(800));
    }

    [Test]
    public void LayOut_AWidgetAddedAfterALayout_LaysItAndItsContainerOut()
    {
        _tree.LayOut(400, 300);

        var legend = _tree.Add(_chart, _row, new WidgetLayout { Height = 20 });
        _tree.LayOut(400, 300);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.WasLaidOutAgain(legend), Is.True, "the widget added");
            Assert.That(_tree.WasLaidOutAgain(_chart), Is.True, "the container it was added to");
            Assert.That(_tree.WasLaidOutAgain(_main), Is.False, "the column holding that container");
            Assert.That(_tree.WasLaidOutAgain(_sidebar), Is.False, "the column beside it");
        });
        Assert.That(_tree.RectangleOf(legend).Height, Is.EqualTo(20));
    }
}
