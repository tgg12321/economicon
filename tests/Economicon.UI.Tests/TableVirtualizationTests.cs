// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a table works on at each scroll position: only the rows its area shows, whatever the source does.
/// The shape is the <c>table-load</c> scenario's — ten thousand rows of eight columns in a 2560×1440 area —
/// so the count these tests hold the table to is the count the budget is written against.
/// </summary>
public class TableVirtualizationTests
{
    private const int Rows = 10_000;
    private const int RowHeight = 24;
    private const int AreaWidth = 2560;
    private const int AreaHeight = 1440;
    private const int VisibleRows = AreaHeight / RowHeight;
    private const int MostRowsLaidOut = VisibleRows + 2;

    // Three pixel sizes is the face's line height, so 8 is the largest a 24-high row holds whole.
    private const int PixelSize = 8;
    private static readonly int[] ColumnWidths = [320, 320, 320, 320, 320, 320, 320, 320];

    private GrownRows _rows = null!;
    private TableWidget _table = null!;
    private WidgetTree _tree = null!;

    [SetUp]
    public void SetUp()
    {
        _rows = new GrownRows(Rows);
        _table = new TableWidget(_rows, ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        _tree = new WidgetTree();
        _tree.AddTable(WidgetTree.Root, _table);
    }

    [TestCase(0, 0, 59, 60, TestName = "LayOut_AtTheTopOfTenThousandRows_LaysOutTheRowsTheAreaShows")]
    [TestCase(120_000, 5000, 5059, 60, TestName = "LayOut_InTheMiddleOfTenThousandRows_LaysOutTheRowsTheAreaShows")]
    [TestCase(238_560, 9940, 9999, 60, TestName = "LayOut_AtTheEndOfTenThousandRows_LaysOutTheRowsTheAreaShows")]
    [TestCase(120_007, 5000, 5060, 61, TestName = "LayOut_PartWayIntoARow_LaysOutOneRowMoreThanTheAreaShows")]
    public void LayOut_AtAScrollPosition_LaysOutOnlyTheRowsTheAreaShows(
        int scrollOffset,
        int firstRow,
        int lastRow,
        int rowsLaidOut)
    {
        _table.ScrollOffset = scrollOffset;

        _tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_table.RowsLaidOut, Is.EqualTo(rowsLaidOut));
            Assert.That(_table.RowsLaidOut, Is.LessThanOrEqualTo(MostRowsLaidOut));
            Assert.That(_table.Cells[0].Row, Is.EqualTo(firstRow));
            Assert.That(_table.Cells[^1].Row, Is.EqualTo(lastRow));
        });
    }

    /// <summary>
    /// An area that is not a whole number of rows high, scrolled part way into a row, is where both of the
    /// two rows of slack are spent: the row half out at the top and the row half in at the bottom. Every
    /// other case here is a whole number of rows high, where one row of slack is enough, so this is what
    /// holds the cell buffer to the count the layout actually writes.
    /// </summary>
    [TestCase(1450, 5061, 62, TestName = "LayOut_InAnAreaSixtyRowsHighAndTen_LaysOutTwoRowsMoreThanTheAreaShows")]
    [TestCase(143, 5006, 7, TestName = "LayOut_InAnAreaFiveRowsHighAndTwentyThree_LaysOutTwoRowsMoreThanTheAreaShows")]
    public void LayOut_PartWayIntoARowOfAnAreaThatIsNotAWholeNumberOfRows_LaysOutTwoRowsMoreThanTheAreaShows(
        int areaHeight,
        int lastRow,
        int rowsLaidOut)
    {
        // The deepest scroll into a row there is, so the row at the top of the area is at its most cut off.
        _table.ScrollOffset = 120_000 + RowHeight - 1;

        _tree.LayOut(AreaWidth, areaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_table.RowsLaidOut, Is.EqualTo(rowsLaidOut));
            Assert.That(_table.RowsLaidOut, Is.LessThanOrEqualTo((areaHeight / RowHeight) + 2));
            Assert.That(_table.Cells[0].Row, Is.EqualTo(5000));
            Assert.That(_table.Cells[^1].Row, Is.EqualTo(lastRow));
        });
    }

    [Test]
    public void LayOut_AnEmptySource_LaysOutNoRowAndNoCell()
    {
        var empty = new GrownRows(0);
        var table = new TableWidget(empty, ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        var tree = new WidgetTree();
        tree.AddTable(WidgetTree.Root, table);

        tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(table.RowsLaidOut, Is.Zero);
            Assert.That(table.Cells.Length, Is.Zero);
        });
    }

    [Test]
    public void LayOut_ASourceOfOneRow_LaysOutThatRow()
    {
        var one = new GrownRows(1);
        var table = new TableWidget(one, ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        var tree = new WidgetTree();
        tree.AddTable(WidgetTree.Root, table);

        tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(table.RowsLaidOut, Is.EqualTo(1));
            Assert.That(
                table.Cells[0],
                Is.EqualTo(
                    new LaidOutCell(
                        0, 0, 0, new LaidOutRect(0, 0, 320, RowHeight), 3 * PixelSize, 2 * PixelSize)));
            Assert.That(table.Cells[^1].Row, Is.Zero);
        });
    }

    [Test]
    public void LayOut_ASourceThatShrankWhileScrolledToTheEnd_PullsTheScrollOffsetBackIntoTheSource()
    {
        _table.ScrollOffset = 238_560;
        _tree.LayOut(AreaWidth, AreaHeight);

        _rows.HeldRows = 100;
        _tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_table.ScrollOffset, Is.EqualTo((100 * RowHeight) - AreaHeight));
            Assert.That(_table.RowsLaidOut, Is.LessThanOrEqualTo(MostRowsLaidOut));
            Assert.That(_table.Cells[^1].Row, Is.EqualTo(99));
        });
    }

    [Test]
    public void LayOut_ASourceThatGrewWhileScrolledToTheEnd_KeepsLayingOutTheRowsTheAreaShows()
    {
        _table.ScrollOffset = 238_560;
        _tree.LayOut(AreaWidth, AreaHeight);

        _rows.HeldRows = Rows + 500;
        _tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_table.ScrollOffset, Is.EqualTo(238_560));
            Assert.That(_table.RowsLaidOut, Is.LessThanOrEqualTo(MostRowsLaidOut));
            Assert.That(_table.Cells[0].Row, Is.EqualTo(9940));
            Assert.That(_table.Cells[^1].Row, Is.EqualTo(9999));
        });
    }

    [Test]
    public void LayOut_ASourceShorterThanTheArea_ScrollsToTheTop()
    {
        _rows.HeldRows = 10;
        _table.ScrollOffset = 238_560;

        _tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_table.ScrollOffset, Is.Zero);
            Assert.That(_table.RowsLaidOut, Is.EqualTo(10));
        });
    }

    [Test]
    public void LayOut_ScrolledPastTheLastRow_LaysOutTheSameCellsAsAtTheFurthestValidOffset()
    {
        _table.ScrollOffset = (Rows * RowHeight) - AreaHeight;
        _tree.LayOut(AreaWidth, AreaHeight);
        var furthest = _table.Cells.ToArray();

        _table.ScrollOffset = int.MaxValue;
        _tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_table.Cells.ToArray(), Is.EqualTo(furthest));
            Assert.That(_table.ScrollOffset, Is.EqualTo((Rows * RowHeight) - AreaHeight));
        });
    }

    [Test]
    public void LayOut_ScrolledAboveTheFirstRow_LaysOutTheSameCellsAsAtTheTop()
    {
        _tree.LayOut(AreaWidth, AreaHeight);
        var top = _table.Cells.ToArray();

        _table.ScrollOffset = int.MinValue;
        _tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_table.Cells.ToArray(), Is.EqualTo(top));
            Assert.That(_table.ScrollOffset, Is.Zero);
        });
    }

    [Test]
    public void LayOut_ARepeatedLayOutWhileTheSourceChangesSize_AllocatesNothing()
    {
        _tree.LayOut(AreaWidth, AreaHeight);
        _tree.LayOut(AreaWidth, AreaHeight);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = 0; frame < 100; frame++)
        {
            _rows.HeldRows = Rows - frame;
            _table.ScrollOffset += RowHeight;
            _tree.LayOut(AreaWidth, AreaHeight);
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    /// <summary>
    /// A source that gains a row every frame, which is the growth every array kept per row has to absorb:
    /// sized to the row count exactly, each of them is built again every frame. The frame that crosses the
    /// room they were built with is taken before the measurement, because growing geometrically costs one
    /// allocation and what is measured is the frames after it.
    /// </summary>
    [TestCase(-1, TestName = "LayOut_AnUnsortedTableOverAGrowingSource_AllocatesNothing")]
    [TestCase(1, TestName = "LayOut_ATableSortedByANumberColumnOverAGrowingSource_AllocatesNothing")]
    [TestCase(0, TestName = "LayOut_ATableSortedByATextColumnOverAGrowingSource_AllocatesNothing")]
    public void LayOut_ARepeatedLayOutWhileTheSourceGrows_AllocatesNothing(int sortedColumn)
    {
        if (sortedColumn != TableWidget.SourceOrder)
        {
            _table.SortBy(sortedColumn, SortDirection.Ascending);
        }

        _rows.ReportRowChanged(Rows - 1);
        _tree.LayOut(AreaWidth, AreaHeight);
        _tree.LayOut(AreaWidth, AreaHeight);
        _rows.HeldRows = Rows + 1;
        _rows.ReportRowChanged(Rows);
        _tree.LayOut(AreaWidth, AreaHeight);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = 0; frame < 100; frame++)
        {
            _rows.HeldRows = Rows + 2 + frame;
            _rows.ReportRowChanged(_rows.HeldRows - 1);
            _table.ScrollOffset += RowHeight;
            _tree.LayOut(AreaWidth, AreaHeight);
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    /// <summary>
    /// A source whose row count a test changes between frames, to stand for one the sim grows or shrinks.
    /// Its values are generated from the row and column, so no array has to grow with it.
    /// </summary>
    private sealed class GrownRows(int rowCount) : RowSource
    {
        /// <summary>How many rows the source holds now; a test changes it between frames.</summary>
        public int HeldRows { get; set; } = rowCount;

        public override int RowCount => HeldRows;

        /// <summary>Reports one row changed, which is what grows the source's own per-row array.</summary>
        public void ReportRowChanged(int row) => ReportChanged(row, 1);

        public override int ColumnCount => 8;

        protected override ColumnKind KindOfColumn(int column) => (column % 3) switch
        {
            0 => ColumnKind.Text,
            1 => ColumnKind.Whole,
            _ => ColumnKind.FixedPoint,
        };

        protected override ReadOnlySpan<char> TextOf(int row, int column) => "row";

        protected override long WholeOf(int row, int column) => row + column;

        protected override Fixed64 FixedPointOf(int row, int column) => Fixed64.FromRaw(row + column);
    }
}
