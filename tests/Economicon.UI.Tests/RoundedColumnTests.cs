// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A table column a layout file gave a count of decimal places: that its cells show that many, rounded and
/// never cut, that a column given none still shows every place, that a copy of the screen reads the same
/// text the cell draws, and that the rounding reaches the display alone - the source's values and the order
/// a sort puts the rows in are the exact ones.
/// </summary>
public class RoundedColumnTests
{
    private const int RowHeight = 20;
    private const int PixelSize = 6;
    private const int DegreesColumn = 1;
    private const int TwoPlaces = 2;
    private static readonly int[] ColumnWidths = [60, 60];

    // 1.9041704354, a price of the idle game's market: the value whose ten places the market screen showed
    // before a column could say how many it wants.
    private static readonly Fixed64 APrice = Fixed64.FromRaw(0x1_E777_B6B2L);

    // 1.9080000000: a cell that cut its places instead of rounding them would show this as 1.90 too, and
    // 1.90 is right for only one of the two.
    private static readonly Fixed64 ADearerPrice = Fixed64.FromRaw(0x1_E872_B021L);

    private WarmthView _view = null!;
    private BoundValues<WarmthView> _bound = null!;

    [SetUp]
    public void SetUp()
    {
        _view = new WarmthView();
        _bound = new BoundValues<WarmthView>(_view);
    }

    [Test]
    public void LayOut_ATableColumnGivenTwoPlaces_ShowsEveryCellOfItRoundedToTwo()
    {
        _view.Readings.Take([Of(1, APrice), Of(2, ADearerPrice)]);
        var table = TableOverTheReadings(TwoPlaces);

        LayOutTwoRows(table);

        Assert.Multiple(() =>
        {
            Assert.That(table.TextOf(table.Cells[1]).ToString(), Is.EqualTo("1.90"));
            Assert.That(table.TextOf(table.Cells[3]).ToString(), Is.EqualTo("1.91"));
        });
    }

    [Test]
    public void LayOut_ATableColumnGivenNoPlaces_ShowsEveryPlaceTheValueHas()
    {
        _view.Readings.Take([Of(1, APrice)]);
        var table = TableOverTheReadings(Fixed64.EveryPlace);

        LayOutTwoRows(table);

        Assert.That(table.TextOf(table.Cells[1]).ToString(), Is.EqualTo("1.9041704354"));
    }

    // The rows as an agent reads them out of a copy of the screen: a copy that formatted a cell its own way
    // would report a price the screen does not show.
    [Test]
    public void Take_ACopyOfAScreenWhoseColumnWasGivenTwoPlaces_ReadsTheSameRoundedText()
    {
        _view.Readings.Take([Of(1, APrice), Of(2, ADearerPrice)]);
        var table = TableOverTheReadings(TwoPlaces);
        var tree = TreeOver(table);
        tree.LayOut(120, 2 * RowHeight);
        var copy = new ScreenCopy();

        copy.Take(tree, frame: 1);

        Assert.That(Rows.Of(copy, 1), Is.EqualTo("0:1,1.90 1:2,1.91"));
    }

    // The places are the column's, not the source's: the value behind the cell is untouched, which is what
    // keeps a sort on the exact order and a chart on the exact number.
    [Test]
    public void SortBy_ATableColumnGivenTwoPlaces_OrdersByTheExactValuesBehindTheCells()
    {
        _view.Readings.Take([Of(1, APrice), Of(2, ADearerPrice)]);
        var table = TableOverTheReadings(TwoPlaces);

        table.SortBy(DegreesColumn, SortDirection.Descending);
        LayOutTwoRows(table);

        Assert.Multiple(() =>
        {
            Assert.That(table.TextOf(table.Cells[0]).ToString(), Is.EqualTo("2"));
            Assert.That(
                table.Rows.FixedPoint(0, DegreesColumn),
                Is.EqualTo(APrice),
                "the source still holds the exact value, rounded or not");
        });
    }

    private static Reading Of(long entity, Fixed64 degrees) =>
        new() { Entity = entity, Degrees = degrees };

    private static void LayOutTwoRows(TableWidget table) => TreeOver(table).LayOut(120, 2 * RowHeight);

    private static WidgetTree TreeOver(TableWidget table)
    {
        var tree = new WidgetTree();
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Table), new WidgetLayout { Grow = 1 }, table);
        return tree;
    }

    private TableWidget TableOverTheReadings(int degreesPlaces) => new(
        _bound.Rows("Readings", _view.Rows),
        ColumnWidths,
        RowHeight,
        new FixedAdvanceFontFace(),
        PixelSize,
        [],
        [Fixed64.EveryPlace, degreesPlaces]);
}
