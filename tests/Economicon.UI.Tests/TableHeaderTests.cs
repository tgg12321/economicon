// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The strip of headers across the top of a table: where a layout puts one header per column, that the rows
/// start under it, and that a click on a header sorts the table by that column and a second click on the same
/// header turns it round.
/// </summary>
[TestFixture]
internal sealed class TableHeaderTests
{
    private const int RowHeight = 20;
    private const int PixelSize = 6;
    private const int ScreenWidth = 180;

    /// <summary>The header and three rows under it, so a sort shows in the rows a layout reaches.</summary>
    private const int ScreenHeight = RowHeight + (3 * RowHeight);

    private const int VisibleRows = 3;

    /// <summary>A point down the middle of the header strip, which sits at the top of the table.</summary>
    private const int DownTheHeader = RowHeight / 2;

    /// <summary>A point down the middle of the first row, which sits under the header.</summary>
    private const int DownTheFirstRow = RowHeight + (RowHeight / 2);

    /// <summary>Across the middle of each column, whose widths are the three below.</summary>
    private const int AcrossTheGoods = 40;
    private const int AcrossTheStock = 100;

    private static readonly int[] ColumnWidths = [80, 40, 60];
    private static readonly string[] Headers = ["good", "stock", "price"];
    private static readonly string[] Names = ["Grain", "Iron", "Cloth", "Wine", "", "Salt"];
    private static readonly long[] Stock = [120L, 4L, 0L, 77L, -12L, 9L];

    private static readonly Fixed64[] Prices =
    [
        Fixed64.FromRaw(1L << 32),
        Fixed64.FromRaw(3L << 31),
        Fixed64.FromRaw(0L),
        Fixed64.FromRaw(5L << 32),
        Fixed64.FromRaw(-(1L << 31)),
        Fixed64.FromRaw(3L),
    ];

    /// <summary>Stock read smallest first, which is the order an ascending sort of that column gives.</summary>
    private static readonly int[] StockUpwards = [4, 2, 1, 5, 3, 0];

    private static readonly int[] StockDownwards = [0, 3, 5, 1, 2, 4];

    /// <summary>
    /// A theme styling the table kind and the header class over it, each colour its own, so a quad painted
    /// from the wrong field shows up as the wrong colour.
    /// </summary>
    private static readonly ResolvedTheme Theme = Themes.Resolved(
        Themes.Style(
            WidgetTree.Table,
            """
            "background": "#010101",
            "surface": "#020202",
            "foreground": "#030303",
            "accent": "#060606"
            """),
        Themes.Style(
            WidgetTree.Table,
            """
            "surface": "#040404",
            "accent": "#050505"
            """,
            TableWidget.HeaderStyleClass));

    private static readonly Rgba RowBackground = new(1, 1, 1, 255);
    private static readonly Rgba Ink = new(3, 3, 3, 255);
    private static readonly Rgba Header = new(4, 4, 4, 255);
    private static readonly Rgba SortedHeader = new(5, 5, 5, 255);

    private WrittenRows _rows = null!;
    private TableWidget _table = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _drawList = null!;

    [SetUp]
    public void SetUp()
    {
        _rows = new WrittenRows([Names, Stock, Prices]);
        _table = new TableWidget(_rows, ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize, Headers);
        _tree = new WidgetTree();
        _tree.Restyle(Theme);
        Trees.WithTable(_tree, _table);
        _drawList = new UiDrawList(new DrawQuad[64], new DrawGlyphRun[64], new LaidOutGlyph[1024]);
        _tree.LayOut(ScreenWidth, ScreenHeight);
    }

    [Test]
    public void LayOut_ATableWithHeaders_PutsOneHeaderAcrossEachColumn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_table.HeaderHeight, Is.EqualTo(RowHeight));
            Assert.That(_table.HeaderOf(0), Is.EqualTo(new LaidOutRect(0, 0, 80, RowHeight)));
            Assert.That(_table.HeaderOf(1), Is.EqualTo(new LaidOutRect(80, 0, 40, RowHeight)));
            Assert.That(_table.HeaderOf(2), Is.EqualTo(new LaidOutRect(120, 0, 60, RowHeight)));
        });
    }

    [Test]
    public void LayOut_ATableWithHeaders_LaysItsRowsOutUnderTheHeader()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_table.RowsLaidOut, Is.EqualTo(VisibleRows));
            Assert.That(_table.Cells[0].Rectangle.Y, Is.EqualTo(RowHeight));
            Assert.That(_table.Cells[^1].Rectangle.Y, Is.EqualTo(VisibleRows * RowHeight));
        });
    }

    [Test]
    public void LayOut_ATableWithNoHeaders_HasNoHeaderStripAndStartsItsRowsAtItsOwnTop()
    {
        var bare = new TableWidget(_rows, ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        PutInItsOwnTree(bare);

        Assert.Multiple(() =>
        {
            Assert.That(bare.HeaderHeight, Is.Zero);
            Assert.That(bare.Cells[0].Rectangle.Y, Is.Zero);
            Assert.That(bare.RowsLaidOut, Is.EqualTo(VisibleRows + 1));
        });
    }

    [Test]
    public void LayOut_ATableNoHigherThanItsHeader_GivesTheHeaderWhatThereIsAndLaysOutNoRow()
    {
        _tree.LayOut(ScreenWidth, RowHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_table.HeaderOf(0).Height, Is.EqualTo(RowHeight));
            Assert.That(_table.RowsLaidOut, Is.Zero);
        });
    }

    [Test]
    public void ReportPointer_AClickOnAHeader_SortsByThatColumnSmallestFirst()
    {
        Click(AcrossTheStock, DownTheHeader);

        Assert.Multiple(() =>
        {
            Assert.That(_table.SortedColumn, Is.EqualTo(1));
            Assert.That(_table.SortedDirection, Is.EqualTo(SortDirection.Ascending));
            Assert.That(_table.SortedRows.ToArray(), Is.EqualTo(StockUpwards));
        });
    }

    [Test]
    public void ReportPointer_ASecondClickOnTheSameHeader_SortsThatColumnTheOtherWay()
    {
        Click(AcrossTheStock, DownTheHeader);

        Click(AcrossTheStock, DownTheHeader);

        Assert.Multiple(() =>
        {
            Assert.That(_table.SortedColumn, Is.EqualTo(1));
            Assert.That(_table.SortedDirection, Is.EqualTo(SortDirection.Descending));
            Assert.That(_table.SortedRows.ToArray(), Is.EqualTo(StockDownwards));
        });
    }

    [Test]
    public void ReportPointer_AClickOnAnotherHeaderAfterOneWasTurnedRound_SortsTheNewColumnSmallestFirst()
    {
        Click(AcrossTheStock, DownTheHeader);
        Click(AcrossTheStock, DownTheHeader);

        Click(AcrossTheGoods, DownTheHeader);

        Assert.Multiple(() =>
        {
            Assert.That(_table.SortedColumn, Is.Zero);
            Assert.That(_table.SortedDirection, Is.EqualTo(SortDirection.Ascending));
            Assert.That(_table.SortedRows[0], Is.EqualTo(4), "the empty name sorts first");
        });
    }

    [Test]
    public void ReportPointer_AClickOnTheRowsOfATableWithHeaders_SortsNothing()
    {
        Click(AcrossTheStock, DownTheFirstRow);

        Assert.That(_table.SortedColumn, Is.EqualTo(TableWidget.SourceOrder));
    }

    [Test]
    public void ReportPointer_AClickAtTheTopOfATableWithNoHeaders_SortsNothing()
    {
        var bare = new TableWidget(_rows, ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        PutInItsOwnTree(bare);

        Click(AcrossTheStock, DownTheHeader);

        Assert.That(bare.SortedColumn, Is.EqualTo(TableWidget.SourceOrder));
    }

    [Test]
    public void WriteDrawList_ATableWithHeaders_WritesEveryHeaderAndItsLabelBeforeTheRows()
    {
        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_drawList.Quads.Length, Is.EqualTo(ColumnWidths.Length + (VisibleRows * 4)));
            Assert.That(_drawList.Quads[0].Rectangle, Is.EqualTo(_table.HeaderOf(0)));
            Assert.That(_drawList.Quads[0].Tint, Is.EqualTo(Header));
            Assert.That(_drawList.Quads[2].Rectangle, Is.EqualTo(_table.HeaderOf(2)));
            Assert.That(
                _drawList.Quads[ColumnWidths.Length].Tint,
                Is.EqualTo(RowBackground),
                "the first row comes after the headers");
            Assert.That(_drawList.GlyphRuns[0].X, Is.EqualTo(_table.HeaderOf(0).X));
            Assert.That(_drawList.GlyphRuns[0].Y, Is.EqualTo(_table.HeaderOf(0).Y));
            Assert.That(_drawList.GlyphRuns[0].Tint, Is.EqualTo(Ink));
            Assert.That(
                _drawList.GlyphRuns.Length,
                Is.EqualTo(ColumnWidths.Length + (VisibleRows * ColumnWidths.Length)));
        });
    }

    [Test]
    public void WriteDrawList_TheHeaderOfTheColumnItIsSortedBy_PaintsItInItsOwnTint()
    {
        Click(AcrossTheStock, DownTheHeader);

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_drawList.Quads[1].Tint, Is.EqualTo(SortedHeader), "the stock column");
            Assert.That(_drawList.Quads[0].Tint, Is.EqualTo(Header), "the goods column");
        });
    }

    [Test]
    public void Constructor_FewerHeadersThanTheSourceHasColumns_IsRefusedNamingBoth()
    {
        var refused = Assert.Throws<ArgumentException>(
            () => new TableWidget(
                _rows, ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize, ["good", "stock"]));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Message, Does.Contain("2 headers"));
            Assert.That(refused.Message, Does.Contain("3 columns"));
        });
    }

    private void PutInItsOwnTree(TableWidget table)
    {
        _tree = new WidgetTree();
        _tree.Restyle(Theme);
        Trees.WithTable(_tree, table);
        _tree.LayOut(ScreenWidth, ScreenHeight);
    }

    private void Click(int xInPixels, int yInPixels)
    {
        _tree.ReportPointer(
            new PointerFrame(xInPixels, yInPixels) { WentDown = true, IsDown = true });
        _tree.ReportPointer(new PointerFrame(xInPixels, yInPixels) { WentUp = true });
        _tree.LayOut(ScreenWidth, ScreenHeight);
    }

    private void Draw()
    {
        _drawList.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_drawList, WidgetLooks.Neutral);
    }
}
