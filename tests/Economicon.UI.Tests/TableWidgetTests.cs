// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Where a table puts its cells: the column x positions come from the column widths, the row y positions
/// from the row height and the scroll offset, and only the rows the area shows are laid out.
/// </summary>
public class TableWidgetTests
{
    private const int RowHeight = 20;
    private static readonly int[] ColumnWidths = [80, 40, 60];
    private static readonly string[] Names = ["Grain", "Iron", "Cloth", "Wine"];
    private static readonly long[] Stock = [120L, 4L, 0L, 77L];

    private static readonly Fixed64[] Prices =
    [
        Fixed64.FromRaw(1L << 32),
        Fixed64.FromRaw(3L << 31),
        Fixed64.FromRaw(0L),
        Fixed64.FromRaw(5L << 32),
    ];

    private WrittenRows _rows = null!;
    private TableWidget _table = null!;
    private WidgetTree _tree = null!;

    [SetUp]
    public void SetUp()
    {
        _rows = new WrittenRows([Names, Stock, Prices]);
        _table = new TableWidget(_rows, ColumnWidths, RowHeight);
        _tree = new WidgetTree();
        _tree.AddTable(WidgetTree.Root, _table);
    }

    [Test]
    public void LayOut_ATableAtTheTopOfItsRows_LaysOutEveryCellOfEveryVisibleRow()
    {
        _tree.LayOut(180, 60);

        Assert.That(_table.Cells.ToArray(), Is.EqualTo(new LaidOutCell[]
        {
            new(0, 0, new LaidOutRect(0, 0, 80, 20)),
            new(0, 1, new LaidOutRect(80, 0, 40, 20)),
            new(0, 2, new LaidOutRect(120, 0, 60, 20)),
            new(1, 0, new LaidOutRect(0, 20, 80, 20)),
            new(1, 1, new LaidOutRect(80, 20, 40, 20)),
            new(1, 2, new LaidOutRect(120, 20, 60, 20)),
            new(2, 0, new LaidOutRect(0, 40, 80, 20)),
            new(2, 1, new LaidOutRect(80, 40, 40, 20)),
            new(2, 2, new LaidOutRect(120, 40, 60, 20)),
        }));
    }

    [Test]
    public void LayOut_ScrolledByAWholeRow_StartsAtThatRowAtTheTopOfTheArea()
    {
        _table.ScrollOffset = 2 * RowHeight;

        _tree.LayOut(180, 40);

        Assert.That(_table.Cells.ToArray(), Is.EqualTo(new LaidOutCell[]
        {
            new(2, 0, new LaidOutRect(0, 0, 80, 20)),
            new(2, 1, new LaidOutRect(80, 0, 40, 20)),
            new(2, 2, new LaidOutRect(120, 0, 60, 20)),
            new(3, 0, new LaidOutRect(0, 20, 80, 20)),
            new(3, 1, new LaidOutRect(80, 20, 40, 20)),
            new(3, 2, new LaidOutRect(120, 20, 60, 20)),
        }));
    }

    [Test]
    public void LayOut_ScrolledPartOfARow_PutsTheFirstRowAboveTheArea()
    {
        _table.ScrollOffset = 5;

        _tree.LayOut(80, 20);

        Assert.That(_table.Cells.ToArray(), Is.EqualTo(new LaidOutCell[]
        {
            new(0, 0, new LaidOutRect(0, -5, 80, 20)),
            new(0, 1, new LaidOutRect(80, -5, 40, 20)),
            new(0, 2, new LaidOutRect(120, -5, 60, 20)),
            new(1, 0, new LaidOutRect(0, 15, 80, 20)),
            new(1, 1, new LaidOutRect(80, 15, 40, 20)),
            new(1, 2, new LaidOutRect(120, 15, 60, 20)),
        }));
    }

    [Test]
    public void LayOut_AnAreaTallerThanTheRows_StopsAtTheLastRow()
    {
        _tree.LayOut(180, 1000);

        Assert.That(_table.Cells.Length, Is.EqualTo(4 * 3));
        Assert.That(_table.Cells[^1], Is.EqualTo(new LaidOutCell(3, 2, new LaidOutRect(120, 60, 60, 20))));
    }

    [Test]
    public void LayOut_ScrolledPastTheLastRow_LaysOutNoCell()
    {
        _table.ScrollOffset = 400;

        _tree.LayOut(180, 60);

        Assert.That(_table.Cells.Length, Is.Zero);
    }

    [Test]
    public void LayOut_AnAreaOfManyRows_LaysOutAtMostTwoRowsMoreThanItShows()
    {
        var many = new WrittenRows([new string[1000], new long[1000], new Fixed64[1000]]);
        var table = new TableWidget(many, ColumnWidths, RowHeight);
        var tree = new WidgetTree();
        tree.AddTable(WidgetTree.Root, table);
        table.ScrollOffset = 7;

        tree.LayOut(180, 20 * 30);

        Assert.That(table.Cells.Length, Is.LessThanOrEqualTo((30 + 2) * 3));
    }

    [Test]
    public void LayOut_ARepeatedLayOutOfTheSameArea_AllocatesNothing()
    {
        _tree.LayOut(180, 60);
        _tree.LayOut(180, 60);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            _table.ScrollOffset = i;
            _tree.LayOut(180, 60);
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    [Test]
    public void ScrollOffset_SetBelowZero_Throws()
    {
        Assert.That(() => _table.ScrollOffset = -1, Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void TableWidget_AColumnWidthForEveryColumnIsMissing_ThrowsNamingBothCounts()
    {
        Assert.That(
            () => new TableWidget(_rows, [80, 40], RowHeight),
            Throws.InstanceOf<ArgumentException>()
                .With.Message.Contains("2").And.Message.Contains("3"));
    }

    [TestCase(0)]
    [TestCase(-20)]
    public void TableWidget_ARowHeightThatIsNotPositive_Throws(int rowHeight)
    {
        Assert.That(
            () => new TableWidget(_rows, ColumnWidths, rowHeight),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }
}
