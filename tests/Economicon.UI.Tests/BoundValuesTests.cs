// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Widgets bound to a view model's properties by name: what each shows after a value was published, and what
/// a frame in which nothing moved costs. A binding resolves its name once; from then on it reads a version
/// and an index, and never a string.
/// </summary>
public class BoundValuesTests
{
    private const int RowHeight = 20;
    private const int PixelSize = 6;
    private static readonly int[] ColumnWidths = [60, 60];

    private WarmthView _view = null!;
    private BoundValues<WarmthView> _bound = null!;

    [SetUp]
    public void SetUp()
    {
        _view = new WarmthView();
        _bound = new BoundValues<WarmthView>(_view);
    }

    [Test]
    public void Refresh_ATextWidgetBoundToATextProperty_ShowsWhatThePropertyHolds()
    {
        var widget = new TextWidget("", new FixedAdvanceFontFace(), PixelSize);
        _bound.Shows(widget, "Place", _view.Text);
        _view.Place = "Rimehold";

        _bound.Refresh(tick: 0);

        Assert.That(widget.Text, Is.EqualTo("Rimehold"));
    }

    [Test]
    public void Shows_ATextWidgetBoundToAPropertyAlreadyFilled_ShowsItWithoutWaitingForAFrame()
    {
        _view.Place = "Rimehold";
        var widget = new TextWidget("", new FixedAdvanceFontFace(), PixelSize);

        _bound.Shows(widget, "Place", _view.Text);

        Assert.That(widget.Text, Is.EqualTo("Rimehold"));
    }

    [Test]
    public void Refresh_ACheckboxBoundToATruthProperty_ShowsWhetherThePropertyIsTrue()
    {
        var widget = new CheckboxWidget("Freezing", new FixedAdvanceFontFace(), PixelSize);
        _bound.Shows(widget, "Freezing", _view.Truth);
        _view.Freezing = true;

        _bound.Refresh(tick: 0);

        Assert.That(widget.Checked, Is.True);
    }

    [Test]
    public void Refresh_AFrameInWhichNoBoundPropertyMoved_WritesIntoNoWidget()
    {
        var text = new TextWidget("", new FixedAdvanceFontFace(), PixelSize);
        var checkbox = new CheckboxWidget("Freezing", new FixedAdvanceFontFace(), PixelSize);
        _bound.Shows(text, "Place", _view.Text);
        _bound.Shows(checkbox, "Freezing", _view.Truth);
        _view.Place = "Rimehold";
        _bound.Refresh(tick: 0);

        Assert.That(_bound.Refresh(tick: 0), Is.Zero);
    }

    [Test]
    public void Refresh_AFrameInWhichOneBoundPropertyMoved_WritesIntoThatWidgetAlone()
    {
        var text = new TextWidget("", new FixedAdvanceFontFace(), PixelSize);
        var checkbox = new CheckboxWidget("Freezing", new FixedAdvanceFontFace(), PixelSize);
        _bound.Shows(text, "Place", _view.Text);
        _bound.Shows(checkbox, "Freezing", _view.Truth);
        _bound.Refresh(tick: 0);
        _view.Freezing = true;

        Assert.That(_bound.Refresh(tick: 0), Is.EqualTo(1));
    }

    // Acceptance of the task this was built for: a frame in which no bound property's version moved lays
    // nothing out again. The refresh writes into no widget, so no widget is stale, so the tree skips it.
    [Test]
    public void LayOut_AFrameInWhichNoBoundPropertyMoved_LaysOutNoBoundWidgetAgain()
    {
        var text = new TextWidget("", new FixedAdvanceFontFace(), PixelSize);
        var checkbox = new CheckboxWidget("Freezing", new FixedAdvanceFontFace(), PixelSize);
        _bound.Shows(text, "Place", _view.Text);
        _bound.Shows(checkbox, "Freezing", _view.Truth);
        var tree = new WidgetTree();
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Text), new WidgetLayout { Grow = 1 }, text);
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Checkbox), new WidgetLayout { Grow = 1 }, checkbox);
        _view.Place = "Rimehold";
        _bound.Refresh(tick: 0);
        tree.LayOut(120, 60);

        _bound.Refresh(tick: 0);
        tree.LayOut(120, 60);

        Assert.That(tree.WidgetsLaidOutAgain, Is.Zero);
    }

    [Test]
    public void Rows_ATableBoundToAListProperty_ShowsTheValuesOfItsRows()
    {
        _view.Readings.Take([new Reading { Entity = 7, Degrees = Fixed64.FromRaw(1L << 32) }]);
        var table = new TableWidget(
            _bound.Rows("Readings", _view.Rows), ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        var tree = new WidgetTree();
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Table), new WidgetLayout { Grow = 1 }, table);

        tree.LayOut(120, RowHeight);

        Assert.Multiple(() =>
        {
            Assert.That(table.TextOf(table.Cells[0]).ToString(), Is.EqualTo("7"));
            Assert.That(table.TextOf(table.Cells[1]).ToString(), Is.EqualTo("1.0000000000"));
        });
    }

    [Test]
    public void Rows_AListBoundToAListProperty_ShowsTheValuesOfItsRows()
    {
        _view.Stations.Take([new Station { Entity = 7 }]);
        var list = new ListWidget(
            _bound.Rows("Stations", _view.Rows), RowHeight, new FixedAdvanceFontFace(), PixelSize);
        var tree = new WidgetTree();
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.List), new WidgetLayout { Grow = 1 }, list);

        tree.LayOut(120, RowHeight);

        Assert.That(list.TextOf(list.RowsShown[0]).ToString(), Is.EqualTo("7"));
    }

    // Rows added and taken away between frames: a table over a bound list shows what the newest publication
    // held, and keeps no row of an older one, however many rows that one had.
    [Test]
    public void LayOut_ABoundListThatGainedAndLostRowsBetweenFrames_ShowsWhatTheNewestRowsHold()
    {
        _view.Readings.Take([Of(7, 1), Of(8, 2)]);
        var table = new TableWidget(
            _bound.Rows("Readings", _view.Rows), ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        var tree = new WidgetTree();
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Table), new WidgetLayout { Grow = 1 }, table);
        tree.LayOut(120, 4 * RowHeight);
        var twoRows = (table.RowsLaidOut, First: table.TextOf(table.Cells[0]).ToString());

        _view.Readings.Take([Of(9, 3), Of(10, 4), Of(11, 5)]);
        tree.LayOut(120, 4 * RowHeight);
        var threeRows = (table.RowsLaidOut, First: table.TextOf(table.Cells[0]).ToString(),
            Last: table.TextOf(table.Cells[4]).ToString());

        _view.Readings.Take([Of(12, 6)]);
        tree.LayOut(120, 4 * RowHeight);

        Assert.Multiple(() =>
        {
            Assert.That(twoRows, Is.EqualTo((2, "7")));
            Assert.That(threeRows, Is.EqualTo((3, "9", "11")));
            Assert.That(table.RowsLaidOut, Is.EqualTo(1));
            Assert.That(table.TextOf(table.Cells[0]).ToString(), Is.EqualTo("12"));
        });
    }

    // A click on a bound button gives the view model's command, which is the one way back to the simulation:
    // what the command does to the game comes back through a publication, never out of the click.
    [Test]
    public void Clicked_TheButtonACommandIsBoundTo_GivesThatCommand()
    {
        var tree = new WidgetTree();
        var button = Button(tree);
        _bound.Gives(tree, button, "warm", _view.Give);

        var gave = _bound.Clicked(tree, button);

        Assert.Multiple(() =>
        {
            Assert.That(gave, Is.True);
            Assert.That(_view.Warmth, Is.EqualTo(1), "the command's own method ran");
        });
    }

    [Test]
    public void Clicked_AWidgetNoCommandIsBoundTo_GivesNothing()
    {
        var tree = new WidgetTree();
        var button = Button(tree);
        var beside = Button(tree);
        _bound.Gives(tree, button, "warm", _view.Give);

        var gave = _bound.Clicked(tree, beside);

        Assert.Multiple(() =>
        {
            Assert.That(gave, Is.False);
            Assert.That(_view.Warmth, Is.Zero);
        });
    }

    // The frame's own report of where a click landed is NoWidget when none did, so a screen hands that
    // straight over rather than guarding every frame.
    [Test]
    public void Clicked_NoWidgetAtAll_GivesNothing()
    {
        var tree = new WidgetTree();
        var button = Button(tree);
        _bound.Gives(tree, button, "warm", _view.Give);

        Assert.That(_bound.Clicked(tree, WidgetTree.NoWidget), Is.False);
    }

    // A widget's index is handed to another widget as soon as the screen is rebuilt, so a binding holds the
    // handle: a click on whatever took the index gives nothing.
    [Test]
    public void Clicked_TheIndexOfARebuiltScreensButton_GivesNothing()
    {
        var tree = new WidgetTree();
        var button = Button(tree);
        _bound.Gives(tree, button, "warm", _view.Give);
        tree.Clear();
        var rebuilt = Button(tree);

        var gave = _bound.Clicked(tree, rebuilt);

        Assert.Multiple(() =>
        {
            Assert.That(rebuilt, Is.EqualTo(button), "the same index, another widget");
            Assert.That(gave, Is.False);
            Assert.That(_view.Warmth, Is.Zero);
        });
    }

    [Test]
    public void Gives_ANameNoCommandOfTheViewModelHas_ThrowsNamingTheViewModelTheNameAndTheNamesItHas()
    {
        var tree = new WidgetTree();
        var button = Button(tree);

        var thrown = Assert.Throws<ArgumentException>(() => _bound.Gives(tree, button, "Place", _view.Give));

        Assert.That(
            thrown.Message,
            Does.Contain("WarmthView").And.Contain("Place").And.Contain("Cool, warm"));
    }

    [Test]
    public void Shows_ANameTheViewModelDoesNotHave_ThrowsNamingTheViewModelTheNameAndTheNamesItHas()
    {
        var widget = new TextWidget("", new FixedAdvanceFontFace(), PixelSize);

        var thrown = Assert.Throws<ArgumentException>(() => _bound.Shows(widget, "Plaice", _view.Text));

        Assert.That(
            thrown.Message,
            Does.Contain("WarmthView")
                .And.Contain("Plaice")
                .And.Contain("Place, Warmth, average, Freezing, Readings, Stations"));
    }

    [Test]
    public void Shows_ANameOfTheWrongKindForTheWidget_ThrowsNamingBothKindsTheViewModelAndTheName()
    {
        var widget = new TextWidget("", new FixedAdvanceFontFace(), PixelSize);

        var thrown = Assert.Throws<ArgumentException>(() => _bound.Shows(widget, "Warmth", _view.Text));

        Assert.That(
            thrown.Message,
            Does.Contain("WarmthView").And.Contain("Warmth").And.Contain("Text").And.Contain("Whole"));
    }

    [Test]
    public void Rows_ANameOfTheWrongKindForATable_ThrowsNamingBothKindsTheViewModelAndTheName()
    {
        var thrown = Assert.Throws<ArgumentException>(() => _bound.Rows("Place", _view.Rows));

        Assert.That(
            thrown.Message,
            Does.Contain("WarmthView").And.Contain("Place").And.Contain("Rows").And.Contain("Text"));
    }

    private static int Button(WidgetTree tree) =>
        tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Grow = 1 },
            new ButtonWidget("Warm", new FixedAdvanceFontFace(), PixelSize));

    private static Reading Of(long entity, long degrees) =>
        new() { Entity = entity, Degrees = Fixed64.FromRaw(degrees << 32) };
}
