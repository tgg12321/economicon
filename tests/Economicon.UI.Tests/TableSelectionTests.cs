// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The row a click on a table picks: that it is the row of the source and not a place on the screen, that it
/// stays with that row through a sort and through scrolling, and that it goes when the source no longer has
/// the row.
/// </summary>
[TestFixture]
internal sealed class TableSelectionTests
{
    private const int RowHeight = 20;
    private const int PixelSize = 6;
    private const int ScreenWidth = 180;

    /// <summary>The header and three rows under it.</summary>
    private const int ScreenHeight = RowHeight + (3 * RowHeight);

    /// <summary>The columns of the source the tests drive, which is what a row's quads come to.</summary>
    private const int Columns = 2;

    /// <summary>A point down the middle of the header strip, which sits at the top of the table.</summary>
    private const int DownTheHeader = RowHeight / 2;

    /// <summary>Points down the middle of the first and the second row the table shows.</summary>
    private const int DownTheFirstRow = RowHeight + (RowHeight / 2);
    private const int DownTheSecondRow = (2 * RowHeight) + (RowHeight / 2);

    /// <summary>Across the middle of the stock column, whose header a click sorts by.</summary>
    private const int AcrossTheStock = 100;

    private static readonly int[] ColumnWidths = [80, 40, 60];
    private static readonly string[] Headers = ["good", "stock"];
    private static readonly string[] Names = ["Grain", "Iron", "Cloth", "Wine", "Salt", "Coal"];
    private static readonly long[] Stock = [120L, 4L, 0L, 77L, -12L, 9L];

    private static readonly WidgetLooks Looks = WidgetLooks.Neutral with
    {
        Table = new TableTints(
            new Rgba(1, 1, 1, 255),
            new Rgba(2, 2, 2, 255),
            new Rgba(3, 3, 3, 255),
            new Rgba(4, 4, 4, 255),
            new Rgba(5, 5, 5, 255),
            new Rgba(6, 6, 6, 255)),
    };

    private WrittenRows _rows = null!;
    private TableWidget _table = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _drawList = null!;

    [SetUp]
    public void SetUp()
    {
        _rows = new WrittenRows([Names, Stock]);
        _table = AnotherTableOf(_rows);
        _drawList = new UiDrawList(new DrawQuad[64], new DrawGlyphRun[64], new LaidOutGlyph[1024]);
    }

    [Test]
    public void ReportPointer_AClickOnARowOfASortedTable_SelectsTheSourceRowItShows()
    {
        Click(AcrossTheStock, DownTheHeader);

        Click(AcrossTheStock, DownTheFirstRow);

        Assert.Multiple(() =>
        {
            Assert.That(_table.SelectedRow, Is.EqualTo(4), "the row holding the least stock");
            Assert.That(_table.Cells[0].Row, Is.EqualTo(4), "which is the row the table shows first");
        });
    }

    [Test]
    public void ReportPointer_AClickOnARowOfAScrolledTable_SelectsTheSourceRowUnderThePointer()
    {
        _table.ScrollOffset = 2 * RowHeight;
        _tree.LayOut(ScreenWidth, ScreenHeight);

        Click(AcrossTheStock, DownTheFirstRow);

        Assert.That(_table.SelectedRow, Is.EqualTo(2));
    }

    [Test]
    public void SortBy_AfterARowWasSelected_LeavesThatSourceRowSelected()
    {
        Click(AcrossTheStock, DownTheSecondRow);

        _table.SortBy(1, SortDirection.Descending);
        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_table.SelectedRow, Is.EqualTo(1));
            Assert.That(_table.Cells[0].Row, Is.Zero, "the table shows other rows now");
        });
    }

    [Test]
    public void ScrollOffset_AfterARowWasSelected_LeavesThatSourceRowSelected()
    {
        Click(AcrossTheStock, DownTheSecondRow);

        _table.ScrollOffset = 3 * RowHeight;
        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_table.SelectedRow, Is.EqualTo(1));
            Assert.That(_table.Cells[0].Row, Is.EqualTo(3), "the row it picked has scrolled out of sight");
        });
    }

    [Test]
    public void LayOut_AfterTheRowItSelectedWentFromTheSource_SelectsNoRowAndNoOtherRowInItsPlace()
    {
        var shrinking = new ShrinkingRows(6);
        var table = AnotherTableOf(shrinking);
        table.Select(5);

        shrinking.ShrinkTo(2);
        _tree.LayOut(ScreenWidth, ScreenHeight);
        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(table.SelectedRow, Is.EqualTo(TableWidget.NoRow));
            Assert.That(
                _drawList.Quads.ToArray().Select(quad => quad.Tint),
                Has.None.EqualTo(Looks.Table.SelectedRow));
        });
    }

    [Test]
    public void ReportPointer_ASecondClickOnTheRowItAlreadySelected_LeavesItSelected()
    {
        Click(AcrossTheStock, DownTheSecondRow);

        Click(AcrossTheStock, DownTheSecondRow);

        Assert.That(_table.SelectedRow, Is.EqualTo(1));
    }

    [Test]
    public void ReportPointer_AClickUnderTheLastRowOfAShortTable_SelectsNoRow()
    {
        var shortTable = AnotherTableOf(new WrittenRows([Names[..1], Stock[..1]]));
        shortTable.Select(0);

        Click(AcrossTheStock, DownTheSecondRow);

        Assert.That(shortTable.SelectedRow, Is.EqualTo(TableWidget.NoRow));
    }

    [Test]
    public void ReportPointer_AClickOnAHeader_SelectsNoRow()
    {
        Click(AcrossTheStock, DownTheSecondRow);

        Click(AcrossTheStock, DownTheHeader);

        Assert.That(_table.SelectedRow, Is.EqualTo(1), "a header sorts and leaves the selection alone");
    }

    [Test]
    public void WriteDrawList_TheRowItSelected_PaintsThatRowsBackgroundInItsOwnTint()
    {
        Click(AcrossTheStock, DownTheSecondRow);

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(
                _drawList.Quads[Columns + 1 + Columns].Tint,
                Is.EqualTo(Looks.Table.SelectedRow),
                "the second row's background");
            Assert.That(
                _drawList.Quads[Columns].Tint,
                Is.EqualTo(Looks.Table.RowBackground),
                "the first row's");
        });
    }

    /// <summary>
    /// The cell boxes of the picked row are in the picked row's colour too. They tile that row's background
    /// exactly, so a tint on the background alone would be covered over and never reach a pixel.
    /// </summary>
    [Test]
    public void WriteDrawList_TheRowItSelected_PaintsThatRowsCellBoxesInItsOwnTintToo()
    {
        Click(AcrossTheStock, DownTheSecondRow);

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(
                _drawList.Quads[Columns + 1 + Columns + 1].Tint,
                Is.EqualTo(Looks.Table.SelectedRow),
                "the second row's first cell box");
            Assert.That(
                _drawList.Quads[Columns + 1].Tint,
                Is.EqualTo(Looks.Table.CellBox),
                "the first row's");
        });
    }

    [Test]
    public void Select_ARowTheSourceDoesNotHave_IsRefused() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => _table.Select(Names.Length));

    [Test]
    public void Select_NoRow_PicksNoRowAtAll()
    {
        Click(AcrossTheStock, DownTheSecondRow);

        _table.Select(TableWidget.NoRow);

        Assert.That(_table.SelectedRow, Is.EqualTo(TableWidget.NoRow));
    }

    private TableWidget AnotherTableOf(RowSource rows)
    {
        var table = new TableWidget(
            rows, ColumnWidths.AsSpan(0, rows.ColumnCount), RowHeight, new FixedAdvanceFontFace(), PixelSize, Headers);
        _tree = new WidgetTree();
        Trees.WithTable(_tree, table);
        _tree.LayOut(ScreenWidth, ScreenHeight);
        return table;
    }

    private void Click(int xInPixels, int yInPixels)
    {
        _tree.ReportPointer(
            new PointerFrame(xInPixels, yInPixels) { WentDown = true, IsDown = true }, Looks);
        _tree.ReportPointer(new PointerFrame(xInPixels, yInPixels) { WentUp = true }, Looks);
        _tree.LayOut(ScreenWidth, ScreenHeight);
    }

    private void Draw()
    {
        _drawList.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_drawList, Looks);
    }

    /// <summary>A source whose rows a test takes away, the way one over live data loses rows.</summary>
    private sealed class ShrinkingRows(int rowCount) : RowSource
    {
        private int _rowCount = rowCount;

        public override int RowCount => _rowCount;

        public override int ColumnCount => 2;

        internal void ShrinkTo(int rows) => _rowCount = rows;

        protected override ColumnKind KindOfColumn(int column) => ColumnKind.Whole;

        protected override long WholeOf(int row, int column) => row;

        protected override ReadOnlySpan<char> TextOf(int row, int column) =>
            throw new NotSupportedException("every column of this source is whole numbers.");

        protected override Economicon.Core.Fixed64 FixedPointOf(int row, int column) =>
            throw new NotSupportedException("every column of this source is whole numbers.");
    }
}
