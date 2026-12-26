// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A table bound to a view model's rows one of whose columns is text: that it shows the name each row
/// carries, sorts by it, shows a name that changed between publications, and cuts a name longer than a cell
/// holds. Without the column the table names no row, and a name it did not cut would be drawn over the cell
/// beside it.
/// </summary>
public class BoundTextColumnTests
{
    private const int RowHeight = 20;
    private const int PixelSize = 6;
    private const int GoodColumn = 0;
    private static readonly int[] ColumnWidths = [60, 60];

    private MarketView _view = null!;
    private BoundValues<MarketView> _bound = null!;

    [SetUp]
    public void SetUp()
    {
        _view = new MarketView();
        _bound = new BoundValues<MarketView>(_view);
    }

    [Test]
    public void LayOut_ATableBoundToRowsWithAColumnOfText_ShowsTheNameEachRowCarries()
    {
        _view.Offers.Take([Of("Grain", 12), Of("Iron", 4)]);
        var table = TableOverTheOffers();

        LayOutTwoRows(table);

        Assert.Multiple(() =>
        {
            Assert.That(table.TextOf(table.Cells[0]).ToString(), Is.EqualTo("Grain"));
            Assert.That(table.TextOf(table.Cells[1]).ToString(), Is.EqualTo("12"));
            Assert.That(table.TextOf(table.Cells[2]).ToString(), Is.EqualTo("Iron"));
            Assert.That(table.TextOf(table.Cells[3]).ToString(), Is.EqualTo("4"));
        });
    }

    // The rows as an agent reads them out of a copy of the screen, which is where a column a game cannot see
    // would show up as a blank cell.
    [Test]
    public void Take_ACopyOfAScreenWhoseTableHasAColumnOfText_CarriesTheNameOfEveryRow()
    {
        _view.Offers.Take([Of("Grain", 12), Of("Iron", 4)]);
        var table = TableOverTheOffers();
        var tree = TreeOver(table);
        tree.LayOut(120, 2 * RowHeight);
        var copy = new ScreenCopy();

        copy.Take(tree, frame: 1);

        Assert.That(Rows.Of(copy, 1), Is.EqualTo("0:Grain,12 1:Iron,4"));
    }

    [Test]
    public void SortBy_ATableBoundToAColumnOfText_PutsItsRowsInThatOrder()
    {
        _view.Offers.Take([Of("Iron", 4), Of("Coal", 9), Of("Grain", 12)]);
        var table = TableOverTheOffers();

        table.SortBy(GoodColumn, SortDirection.Ascending);
        LayOutTwoRows(table);

        Assert.That(table.TextOf(table.Cells[0]).ToString(), Is.EqualTo("Coal"));
    }

    // A row whose name moved and whose numbers did not: the comparison that says which rows changed reads
    // the words, so the table builds that cell's text again instead of keeping the name of the old row.
    [Test]
    public void LayOut_ARowWhoseNameAloneChangedBetweenPublications_ShowsTheNewName()
    {
        _view.Offers.Take([Of("Grain", 12)]);
        var table = TableOverTheOffers();
        LayOutTwoRows(table);

        _view.Offers.Take([Of("Barley", 12)]);
        LayOutTwoRows(table);

        Assert.Multiple(() =>
        {
            Assert.That(table.TextOf(table.Cells[0]).ToString(), Is.EqualTo("Barley"));
            Assert.That(_view.Offers.ChangesApplied, Is.EqualTo(1));
        });
    }

    [Test]
    public void LayOut_ARowWhoseNameIsLongerThanACellHolds_ShowsItCutToTheCell()
    {
        var name = new string('o', CellWords.CharactersPerCell + 7);
        _view.Offers.Take([Of(name, 12)]);
        var table = TableOverTheOffers();

        LayOutTwoRows(table);

        Assert.That(
            table.TextOf(table.Cells[0]).ToString(),
            Is.EqualTo(name[..CellWords.CharactersPerCell]));
    }

    private static Offer Of(string good, long stock) =>
        new() { Good = CellWords.Of(good), Stock = stock };

    private static void LayOutTwoRows(TableWidget table) => TreeOver(table).LayOut(120, 2 * RowHeight);

    private static WidgetTree TreeOver(TableWidget table)
    {
        var tree = new WidgetTree();
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Table), new WidgetLayout { Grow = 1 }, table);
        return tree;
    }

    private TableWidget TableOverTheOffers() => new(
        _bound.Rows("Offers", _view.Rows), ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);
}
