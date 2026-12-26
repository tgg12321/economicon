// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a frame of the <c>table-load</c> shape costs the heap: ten thousand rows of eight columns in a
/// 2560×1440 area, scrolled a row a frame, with every visible cell's value formatted and laid out again and
/// written to a draw list, and the whole ten thousand sorted. The budget is 0 bytes a frame, so none of that
/// may touch the heap after the first frame.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class TableTextAllocationTests
{
    private const int Rows = 10_000;
    private const int Columns = 8;
    private const int RowHeight = 24;
    private const int AreaWidth = 2560;
    private const int AreaHeight = 1440;
    private const int VisibleRows = AreaHeight / RowHeight;

    /// <summary>The rows a layout of this area can reach: its own, and the one part way out at each end.</summary>
    private const int RowSlots = VisibleRows + 2;

    // Three pixel sizes is the face's line height, so 8 is the largest text a 24-high row holds whole.
    private const int PixelSize = 8;

    /// <summary>What the <c>table-load</c> scenario moves and reports in a frame.</summary>
    private const int ChangedRowsPerFrame = 1_000;

    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 500;

    private const int TextColumn = 0;
    private const int WholeColumn = 1;

    // A sort reads all ten thousand rows, so fewer runs keep this a fast test; a sort that allocated at all
    // would show up on the very first measured one.
    private const int WarmUpSorts = 3;
    private const int MeasuredSorts = 30;

    private static readonly int[] ColumnWidths = [320, 320, 320, 320, 320, 320, 320, 320];

    // Two places on every column: the fixed-point ones round to two and the rest have no places to show.
    private static readonly int[] TwoPlaces = [2, 2, 2, 2, 2, 2, 2, 2];

    private static readonly TableTints Tints = new(
        new Rgba(16, 16, 16, 255), new Rgba(32, 32, 32, 255), new Rgba(224, 224, 224, 255),
        new Rgba(100, 110, 120, 255),
        new Rgba(130, 140, 150, 255),
        new Rgba(160, 170, 180, 255),
        new Rgba(190, 200, 210, 255));

    private TableLoadRows _rows = null!;
    private TableWidget _table = null!;
    private TableWidget _rounded = null!;
    private WidgetTree _tree = null!;
    private WidgetTree _roundedTree = null!;
    private UiDrawList _list = null!;

    [SetUp]
    public void SetUp()
    {
        _rows = new TableLoadRows(Rows);
        _table = new TableWidget(_rows, ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        _tree = new WidgetTree();
        Trees.WithTable(_tree, _table);
        _rounded = new TableWidget(
            _rows, ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize, [], TwoPlaces);
        _roundedTree = new WidgetTree();
        Trees.WithTable(_roundedTree, _rounded);

        // The buffers are the caller's, sized once for the most the area can show: one background quad and
        // one box quad per visible cell, a run per cell and the most glyphs a cell's text can hold.
        _list = new UiDrawList(
            new DrawQuad[RowSlots * (1 + Columns)],
            new DrawGlyphRun[RowSlots * Columns],
            new LaidOutGlyph[RowSlots * Columns * TableWidget.CharactersPerCell]);
    }

    [Test]
    public void LayOut_AWarmedFrameThatFormatsEveryVisibleCellOfTenThousandRows_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, ScrollARowAndLayOut);
        var cellsOfTheLastFrame = _table.Cells.Length;
        ScrollARowAndLayOut(0);

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // Every frame landed on a row boundary, so the area showed its whole rows and nothing beyond.
            Assert.That(cellsOfTheLastFrame, Is.EqualTo(VisibleRows * Columns));

            // Back at the top after five hundred frames, the first row still formats all three kinds.
            Assert.That(_table.TextOf(_table.Cells[0]).ToString(), Is.EqualTo("Grain"));
            Assert.That(_table.TextOf(_table.Cells[1]).ToString(), Is.EqualTo("-1"));
            Assert.That(_table.TextOf(_table.Cells[2]).ToString(), Is.EqualTo("0.0000000000"));
        });
    }

    // Rounding for display is work the frame does per visible cell, so it has to stay inside the same
    // 0 bytes: a format string, a table of powers or a string per cell would each show up here.
    [Test]
    public void LayOut_AWarmedFrameWhoseColumnsRoundToTwoPlaces_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, ScrollARowAndLayOutRounded);
        ScrollARowAndLayOutRounded(0);

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(
                _rounded.TextOf(_rounded.Cells[2]).ToString(),
                Is.EqualTo("0.00"),
                "the fixed-point column rounded to the two places it was given");
            Assert.That(
                _rounded.TextOf(_rounded.Cells[1]).ToString(),
                Is.EqualTo("-1"),
                "a whole number has no places to show and ignores the count");
        });
    }

    [Test]
    public void LayOut_AWarmedFrameWithAThousandRowsReportedChanged_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, ChangeRowsScrollARowAndLayOut);
        var rebuiltInTheLastFrame = _table.CellTextsRebuilt;

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // The window of changed rows sweeps past the view, so the last frame did rebuild text.
            Assert.That(rebuiltInTheLastFrame, Is.GreaterThan(0));
        });
    }

    [Test]
    public void WriteDrawList_AWarmedFrameOfTenThousandRowsWrittenToADrawList_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, ChangeRowsScrollARowAndWriteDrawList);

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // The last frame really did write a whole screen of the table, not an empty list.
            Assert.That(_list.Quads.Length, Is.EqualTo(VisibleRows * (1 + Columns)));
            Assert.That(_list.GlyphRuns.Length, Is.EqualTo(VisibleRows * Columns));
            Assert.That(_list.Glyphs.Length, Is.GreaterThan(VisibleRows * Columns));
        });
    }

    [Test]
    public void SortBy_AWarmedTableSortedAgainAfterItsValuesMoved_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpSorts, MeasuredSorts, ChangeRowsAndSortTheSameColumn);
        var leadingRow = _table.SortedRows[0];
        var rowsInTheOrder = _table.SortedRows.Length;

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(rowsInTheOrder, Is.EqualTo(Rows));

            // This column's values fall as the row rises, so row 0 holds the largest and an ascending sort
            // cannot leave it leading: an order that stayed the source's own would.
            Assert.That(leadingRow, Is.Not.Zero);
        });
    }

    [Test]
    public void SortBy_AWarmedTableSortedByEachColumnKindBothWays_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpSorts, MeasuredSorts, SortByTheNextColumnKind);
        _table.SortBy(TextColumn, SortDirection.Descending);
        var leadingRow = _table.SortedRows[0];
        var rowsInTheOrder = _table.SortedRows.Length;

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(rowsInTheOrder, Is.EqualTo(Rows));

            // "Iron ore" is the odd rows' text and the largest of the two, so it leads, and the five thousand
            // rows holding it tie: the first of them by row number is row 1.
            Assert.That(leadingRow, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A frame that re-sorts the column it is already sorted by after the source moved a thousand values:
    /// the order the last sort left is still there to start from.
    /// </summary>
    private void ChangeRowsAndSortTheSameColumn(int sort)
    {
        _rows.Change(sort % (Rows - ChangedRowsPerFrame), ChangedRowsPerFrame);
        _table.SortBy(WholeColumn, SortDirection.Ascending);
    }

    /// <summary>
    /// A frame that sorts by a different column from the last, walking the three kinds and both directions,
    /// so the order is built from scratch and the text keys are read as well as the numbers.
    /// </summary>
    private void SortByTheNextColumnKind(int sort) =>
        _table.SortBy(sort % 3, (sort % 2) == 0 ? SortDirection.Ascending : SortDirection.Descending);

    /// <summary>A <c>table-load</c> frame that also draws: the list is emptied and written again.</summary>
    private void ChangeRowsScrollARowAndWriteDrawList(int frame)
    {
        ChangeRowsScrollARowAndLayOut(frame);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _table.WriteDrawList(_list, Tints);
    }

    /// <summary>
    /// A <c>table-load</c> frame: the source moves a thousand rows' values and reports them, and the table
    /// scrolls a row. The window of changed rows walks with the view, so every frame has some of it on screen.
    /// </summary>
    private void ChangeRowsScrollARowAndLayOut(int frame)
    {
        _rows.Change(frame % (Rows - ChangedRowsPerFrame), ChangedRowsPerFrame);
        ScrollARowAndLayOut(frame);
    }

    private void ScrollARowAndLayOut(int frame)
    {
        _table.ScrollOffset = frame * RowHeight;
        _tree.LayOut(AreaWidth, AreaHeight);
    }

    private void ScrollARowAndLayOutRounded(int frame)
    {
        _rounded.ScrollOffset = frame * RowHeight;
        _roundedTree.LayOut(AreaWidth, AreaHeight);
    }

    /// <summary>
    /// The <c>table-load</c> source: eight columns of the three kinds, whose values come from the row so that
    /// scrolling gives the table different text to format every frame.
    /// </summary>
    private sealed class TableLoadRows(int rowCount) : RowSource
    {
        /// <summary>How often each row's numbers have been moved, which is what they are made from.</summary>
        private readonly int[] _moves = new int[rowCount];

        public override int RowCount => rowCount;

        public override int ColumnCount => Columns;

        /// <summary>Moves the numbers of a run of rows and reports the run, as a live source would.</summary>
        internal void Change(int firstRow, int rows)
        {
            for (var row = firstRow; row < firstRow + rows; row++)
            {
                _moves[row]++;
            }

            ReportChanged(firstRow, rows);
        }

        protected override ColumnKind KindOfColumn(int column) => (column % 3) switch
        {
            0 => ColumnKind.Text,
            1 => ColumnKind.Whole,
            _ => ColumnKind.FixedPoint,
        };

        protected override ReadOnlySpan<char> TextOf(int row, int column) =>
            (row % 2) == 0 ? "Grain" : "Iron ore";

        protected override long WholeOf(int row, int column) => -((long)row * column) - 1 - _moves[row];

        protected override Fixed64 FixedPointOf(int row, int column) =>
            Fixed64.FromRaw(((long)row * column) + _moves[row]);
    }
}
