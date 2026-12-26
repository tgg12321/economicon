// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a frame of a bound list costs the heap: taking a copy of its rows, and laying out a table over them
/// where one column is text. The budget is 0 bytes a frame, so once the buffers have grown to the size the
/// list settled at, neither the copy, nor working out which rows moved, nor reading a row's words may touch
/// the heap.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class RowsOfAllocationTests
{
    private const int Rows = 10_000;
    private const int RowHeight = 20;
    private const int PixelSize = 6;
    private const int AreaWidth = 120;
    private const int AreaHeight = 10 * RowHeight;

    private static readonly int[] ColumnWidths = [60, 60];

    /// <summary>Names of different lengths, so a cell whose words shrank or grew is laid out again.</summary>
    private static readonly string[] Names = ["Grain", "Iron", "Coal", "Timber", "Wine", "Salt"];

    [Test]
    public void Take_RowsOfASizeAlreadyHeld_AllocatesNothing()
    {
        var rows = new WarmthView().Readings;
        var taken = new Reading[Rows];
        rows.Take(taken);

        var allocated = Allocation.Measure(8, 64, run =>
        {
            taken[run % Rows].Degrees = Fixed64.FromRaw(run);
            rows.Take(taken);
        });

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void Take_RowsWithAColumnOfTextAlreadyHeld_AllocatesNothing()
    {
        var view = new MarketView();
        var taken = new Offer[Rows];
        view.Offers.Take(taken);

        var allocated = Allocation.Measure(8, 64, run =>
        {
            taken[run % Rows].Good = CellWords.Of(Names[run % Names.Length]);
            view.Offers.Take(taken);
        });

        Assert.That(allocated, Is.Zero);
    }

    // A frame of the whole screen path over a column of text: the copy, the comparison, and the table
    // formatting and laying out every visible cell from the words the rows carry.
    [Test]
    public void LayOut_AFrameOfATableOverBoundRowsWithAColumnOfText_AllocatesNothing()
    {
        var view = new MarketView();
        var bound = new BoundValues<MarketView>(view);
        var taken = new Offer[Rows];
        view.Offers.Take(taken);
        var table = new TableWidget(
            bound.Rows("Offers", view.Rows), ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        var tree = new WidgetTree();
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Table), new WidgetLayout { Grow = 1 }, table);
        tree.LayOut(AreaWidth, AreaHeight);

        var allocated = Allocation.Measure(8, 64, run =>
        {
            taken[run % Rows].Good = CellWords.Of(Names[run % Names.Length]);
            view.Offers.Take(taken);
            bound.Refresh(run);
            tree.LayOut(AreaWidth, AreaHeight);
        });

        Assert.That(allocated, Is.Zero);
    }
}
