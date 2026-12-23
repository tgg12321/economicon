// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a changed clip makes the tree lay out again. A widget whose own box is identical can still show
/// something else once the scroll container above it clips it to another area, so a layout that compared
/// boxes alone would keep what the old, smaller clip revealed. Two hundred rows of twenty units in a scroll
/// container that fills the screen, so the rows the table works on are the rows the screen's height shows.
/// </summary>
[TestFixture]
internal sealed class ClippedLayoutCacheTests
{
    private const int RowHeight = 20;
    private const int SourceRows = 200;
    private const int TableWidth = 300;
    private const int TableHeight = SourceRows * RowHeight;
    private const int ShortScreen = 100;
    private const int TallScreen = 500;
    private const int RowsTheShortScreenShows = ShortScreen / RowHeight;
    private const int RowsTheTallScreenShows = TallScreen / RowHeight;
    private const int Columns = 2;

    private static readonly int[] ColumnWidths = [150, 150];
    private static readonly TableTints Tints =
        new(new Rgba(10, 10, 10, 255), new Rgba(20, 20, 20, 255), new Rgba(30, 30, 30, 255),
        new Rgba(100, 110, 120, 255),
        new Rgba(130, 140, 150, 255),
        new Rgba(160, 170, 180, 255));

    private TableWidget _table = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private int _scroll;
    private int _tableWidget;

    [SetUp]
    public void SetUp()
    {
        var texts = new string[SourceRows];
        Array.Fill(texts, "cell");
        _table = new TableWidget(
            new WrittenRows([texts, texts]), ColumnWidths, RowHeight, new FixedAdvanceFontFace(), 6);
        _tree = new WidgetTree();
        _scroll = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Grow = 1 });
        _tableWidget = _tree.Add(
            _scroll,
            _tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Width = TableWidth, Height = TableHeight },
            _table);
        _list = new UiDrawList(new DrawQuad[128], new DrawGlyphRun[64], new LaidOutGlyph[2048]);
    }

    [Test]
    public void LayOut_AtATallerScreenAtTheSameScale_LaysTheTableOutAgainForTheRowsTheBiggerClipShows()
    {
        _tree.LayOut(TableWidth, ShortScreen);
        var rowsAtTheShortScreen = _table.RowsLaidOut;

        _tree.LayOut(TableWidth, TallScreen);

        Assert.Multiple(() =>
        {
            Assert.That(rowsAtTheShortScreen, Is.EqualTo(RowsTheShortScreenShows));
            Assert.That(_table.RowsLaidOut, Is.EqualTo(RowsTheTallScreenShows));
            Assert.That(
                _tree.RectangleOf(_tableWidget),
                Is.EqualTo(new LaidOutRect(0, 0, TableWidth, TableHeight)),
                "the table's own box, which both screens give it whole");
            Assert.That(_tree.WasLaidOutAgain(_tableWidget), Is.True, "the table");
        });
    }

    [Test]
    public void WriteDrawList_AtATallerScreenAtTheSameScale_PaintsDownToTheNewClipsLowestEdge()
    {
        _tree.LayOut(TableWidth, ShortScreen);

        _tree.LayOut(TableWidth, TallScreen);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, WidgetLooks.Neutral with { Table = Tints });

        Assert.Multiple(() =>
        {
            Assert.That(LowestPaintedEdge(), Is.EqualTo(TallScreen));
            Assert.That(_list.Quads.Length, Is.EqualTo(RowsTheTallScreenShows * (1 + Columns)));
        });
    }

    /// <summary>
    /// The window-resize-at-equal-scale case: the three resolutions this goal lays out at, with no scale
    /// change to make the whole screen stale, so only a clip tells the table that it shows more.
    /// </summary>
    [Test]
    public void LayOut_AtATallerResolutionAtTheSameScale_ShowsTheRowsThatResolutionHoldsAndNoStaleSweep()
    {
        _tree.LayOut(1920, 1080, UiScale.One);
        var rowsAt1080 = _table.RowsLaidOut;

        _tree.LayOut(2560, 1440, UiScale.One);

        Assert.Multiple(() =>
        {
            Assert.That(rowsAt1080, Is.EqualTo(1080 / RowHeight));
            Assert.That(_table.RowsLaidOut, Is.EqualTo(1440 / RowHeight));
            Assert.That(_tree.StaleSweeps, Is.Zero, "no scale change swept the screen");
        });
    }

    [Test]
    public void SetLayout_PaddingThatShrinksAScrollContainersClip_LaysOutAgainWhatItClips()
    {
        _tree.LayOut(TableWidth, ShortScreen);
        var box = _tree.RectangleOf(_tableWidget);

        _tree.SetLayout(_scroll, new WidgetLayout { Grow = 1, Padding = new Padding(0, 0, 0, 60) });
        _tree.LayOut(TableWidth, ShortScreen);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.RectangleOf(_tableWidget), Is.EqualTo(box), "the table's own box, unchanged");
            Assert.That(_tree.ClipOf(_tableWidget), Is.EqualTo(new LaidOutRect(0, 0, TableWidth, 40)));
            Assert.That(_tree.WasLaidOutAgain(_tableWidget), Is.True, "the table the container clips");
            Assert.That(_table.RowsLaidOut, Is.EqualTo(40 / RowHeight));
        });
    }

    /// <summary>
    /// A container that clips nothing itself passes the clip through, so a clip the scroll container changed
    /// must reach past a widget the layout found nothing to do on. The column here is short enough to sit
    /// inside both clips whole, and the table overflows it.
    /// </summary>
    [Test]
    public void LayOut_AtATallerScreen_LaysOutAgainATableBelowAWidgetThatDidNotMove()
    {
        var tree = new WidgetTree();
        var scroll = tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Grow = 1 });
        var column = tree.Add(
            scroll, tree.KindFor(WidgetTree.Column), new WidgetLayout { Width = TableWidth, Height = 50 });
        var texts = new string[SourceRows];
        Array.Fill(texts, "cell");
        var table = new TableWidget(
            new WrittenRows([texts, texts]), ColumnWidths, RowHeight, new FixedAdvanceFontFace(), 6);
        var widget = tree.Add(
            column,
            tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Width = TableWidth, Height = TableHeight },
            table);
        tree.LayOut(TableWidth, ShortScreen);
        var box = tree.RectangleOf(column);

        tree.LayOut(TableWidth, TallScreen);

        Assert.Multiple(() =>
        {
            Assert.That(tree.RectangleOf(column), Is.EqualTo(box), "the column, which sits inside both clips");
            Assert.That(tree.WasLaidOutAgain(column), Is.False, "the column, which nothing moved");
            Assert.That(tree.WasLaidOutAgain(widget), Is.True, "the table below it, which shows more");
            Assert.That(table.RowsLaidOut, Is.EqualTo(RowsTheTallScreenShows));
        });
    }

    [Test]
    public void LayOut_TwiceAtTheSameScreenAndScale_LaysNothingOutAgain()
    {
        _tree.LayOut(TableWidth, TallScreen);

        _tree.LayOut(TableWidth, TallScreen);

        Assert.That(_tree.WidgetsLaidOutAgain, Is.Zero);
    }

    // The bottom of the lowest quad the table painted, which is where a row background stops.
    private int LowestPaintedEdge()
    {
        var lowest = 0;
        foreach (var quad in _list.Quads)
        {
            var bottom = quad.Rectangle.Y + quad.Rectangle.Height;
            if (bottom > lowest)
            {
                lowest = bottom;
            }
        }

        return lowest;
    }
}
