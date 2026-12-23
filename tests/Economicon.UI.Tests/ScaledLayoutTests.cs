// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// One screen laid out at the three resolutions the goal names: 1920x1080 with nothing scaled, 2560x1440 at
/// 4/3 and 3840x2160 at 2. The logical layout is the same screen all three times and only the pixels differ,
/// and a player multiplier reflows that same screen inside the same window.
/// </summary>
public class ScaledLayoutTests
{
    // The sidebar is an odd width on purpose: 305 units is 406 2/3 pixels at 4/3, so its edge is one the
    // rounding has to settle.
    private const int SidebarWidth = 305;
    private const int HeaderHeight = 25;
    private const int SidebarGap = 5;
    private const int RowHeight = 25;

    private static readonly int[] ColumnWidths = [80, 40, 60];

    // Eight columns that together are the whole width of the table they fill.
    private static readonly int[] WideColumns = [320, 320, 320, 320, 320, 320, 320, 320];

    // Where those eight columns start and end in pixels at 4/3, each edge rounded once.
    private static readonly int[] WideColumnsStartAt = [0, 427, 853, 1280, 1707, 2133, 2560, 2987];
    private static readonly int[] WideColumnsEndAt = [427, 853, 1280, 1707, 2133, 2560, 2987, 3413];

    private WidgetTree _tree = null!;
    private TableWidget _table = null!;
    private int _screen;
    private int _sidebar;
    private int _header;
    private int _body;
    private int _tableWidget;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        var row = _tree.KindFor(WidgetTree.Row);
        var column = _tree.KindFor(WidgetTree.Column);
        _table = new TableWidget(
            new WrittenRows([new string[200], new long[200], new Economicon.Core.Fixed64[200]]),
            ColumnWidths,
            RowHeight,
            new FixedAdvanceFontFace(),
            6);

        _screen = _tree.Add(
            WidgetTree.Root, row, new WidgetLayout { Grow = 1, CrossAlignment = CrossAlignment.Stretch });
        _sidebar = _tree.Add(
            _screen,
            column,
            new WidgetLayout { Width = SidebarWidth, Gap = SidebarGap, CrossAlignment = CrossAlignment.Stretch });
        _tableWidget = _tree.Add(
            _screen, _tree.KindFor(WidgetTree.Table), new WidgetLayout { Grow = 1 }, _tree.PayloadForTable(_table));
        _header = _tree.Add(_sidebar, row, new WidgetLayout { Height = HeaderHeight });
        _body = _tree.Add(_sidebar, row, new WidgetLayout { Grow = 1 });
    }

    [Test]
    public void LayOut_TheSameScreenAtTheThreeResolutions_LaysTheSameLogicalScreenOutEveryTime()
    {
        _tree.LayOut(1920, 1080, UiScale.One);
        var atOne = RectanglesOfTheScreen();
        var rowsAtOne = _table.RowsLaidOut;

        _tree.LayOut(2560, 1440, UiScale.OfRatio(4, 3));
        var atFourThirds = RectanglesOfTheScreen();
        var rowsAtFourThirds = _table.RowsLaidOut;

        _tree.LayOut(3840, 2160, UiScale.OfRatio(2, 1));

        Assert.That(_tree.Count, Is.EqualTo(6), "the same widgets, whatever the resolution");
        Assert.That(atFourThirds, Is.EqualTo(atOne));
        Assert.That(RectanglesOfTheScreen(), Is.EqualTo(atOne));
        Assert.That(rowsAtFourThirds, Is.EqualTo(rowsAtOne));
        Assert.That(_table.RowsLaidOut, Is.EqualTo(rowsAtOne));
    }

    [Test]
    public void PixelRectangleOf_TheSameScreenAtTheThreeResolutions_FillsEachTargetExactly()
    {
        _tree.LayOut(1920, 1080, UiScale.One);
        Assert.That(_tree.PixelRectangleOf(WidgetTree.Root), Is.EqualTo(new LaidOutRect(0, 0, 1920, 1080)));

        _tree.LayOut(2560, 1440, UiScale.OfRatio(4, 3));
        Assert.That(_tree.PixelRectangleOf(WidgetTree.Root), Is.EqualTo(new LaidOutRect(0, 0, 2560, 1440)));

        _tree.LayOut(3840, 2160, UiScale.OfRatio(2, 1));
        Assert.That(_tree.PixelRectangleOf(WidgetTree.Root), Is.EqualTo(new LaidOutRect(0, 0, 3840, 2160)));
    }

    [Test]
    public void PixelRectangleOf_EveryWidgetAtFourThirds_IsItsLogicalRectangleTimesTheScaleWithinOnePixel()
    {
        var scale = UiScale.OfRatio(4, 3);

        _tree.LayOut(2560, 1440, scale);

        // Checked widget by widget rather than in a loop: each edge is 4/3 of its logical unit, rounded once.
        AssertWithinOnePixel(WidgetTree.Root, scale);
        AssertWithinOnePixel(_screen, scale);
        AssertWithinOnePixel(_sidebar, scale);
        AssertWithinOnePixel(_header, scale);
        AssertWithinOnePixel(_body, scale);
        AssertWithinOnePixel(_tableWidget, scale);
    }

    [Test]
    public void PixelRectangleOf_NeighboursThatTouchInLogicalUnits_NeitherGapNorOverlapAtFourThirds()
    {
        _tree.LayOut(2560, 1440, UiScale.OfRatio(4, 3));

        // The sidebar's right edge is the table's left edge: 305 units is 406 2/3 pixels, rounded once to 407.
        var sidebar = _tree.PixelRectangleOf(_sidebar);
        var table = _tree.PixelRectangleOf(_tableWidget);
        Assert.That(sidebar.X + sidebar.Width, Is.EqualTo(407));
        Assert.That(table.X, Is.EqualTo(407));
        Assert.That(table.X + table.Width, Is.EqualTo(2560), "the table reaches the screen's own right edge");

        // Inside the sidebar the gap between the header and the body is the same both ways.
        var header = _tree.PixelRectangleOf(_header);
        var body = _tree.PixelRectangleOf(_body);
        Assert.That(header.Y + header.Height, Is.EqualTo(33));
        Assert.That(body.Y, Is.EqualTo(40), "the 5-unit gap is 6 2/3 pixels, from the rounded edge 33 to 40");
        Assert.That(body.Y + body.Height, Is.EqualTo(1440));
    }

    [Test]
    public void LayOut_APlayerMultiplierOfOneAndAQuarter_ReflowsInsideTheSameWindow()
    {
        _tree.LayOut(1920, 1080, UiScale.One);
        var sidebarAtOne = _tree.RectangleOf(_sidebar);

        _tree.LayOut(1920, 1080, UiScale.Of(1f, 125));

        // The window is the same 1920x1080 of pixels, so the root's pixel rectangle does not move.
        Assert.That(_tree.PixelRectangleOf(WidgetTree.Root), Is.EqualTo(new LaidOutRect(0, 0, 1920, 1080)));

        // The screen it lays out is 1536x864 logical units now, so the same sidebar takes more of it and the
        // table takes less: the layout reflowed rather than being stretched.
        Assert.That(_tree.RectangleOf(WidgetTree.Root), Is.EqualTo(new LaidOutRect(0, 0, 1536, 864)));
        Assert.That(_tree.RectangleOf(_sidebar), Is.EqualTo(sidebarAtOne with { Height = 864 }));
        Assert.That(_tree.RectangleOf(_tableWidget).Width, Is.EqualTo(1536 - SidebarWidth));

        // In pixels every size is 1.25 times what it was: the sidebar is 305 units, which is 381 1/4 pixels.
        Assert.That(_tree.PixelRectangleOf(_sidebar), Is.EqualTo(new LaidOutRect(0, 0, 381, 1080)));
        Assert.That(_tree.PixelRectangleOf(_header).Height, Is.EqualTo(31), "25 units is 31 1/4 pixels");
    }

    [Test]
    public void PixelsOf_ATablesColumnEdgesAtFourThirds_NeitherGapNorOverlapAndEndAtTheTablesOwnEdge()
    {
        // 3414 pixels at 4/3 is 2560 logical units, which the eight columns fill exactly. 320 units is
        // 426 2/3 pixels, so every column edge is one the rounding has to settle: rounding each width on its
        // own would make all eight 427 and overrun the table by three pixels.
        var scale = UiScale.OfRatio(4, 3);
        var table = TableFillingItsWidth();
        var tree = new WidgetTree();
        var widget = tree.Add(
            WidgetTree.Root, tree.KindFor(WidgetTree.Table), new WidgetLayout { Grow = 1 },
            tree.PayloadForTable(table));

        tree.LayOut(3414, 1920, scale);

        var (left, right) = ColumnEdgesInPixels(table, scale);
        Assert.That(left, Is.EqualTo(WideColumnsStartAt));
        Assert.That(right, Is.EqualTo(WideColumnsEndAt), "every column starts where the one before it ends");
        var pixels = tree.PixelRectangleOf(widget);
        Assert.That(right[^1], Is.EqualTo(pixels.X + pixels.Width), "the last column ends at the table's edge");
    }

    [Test]
    public void PixelRectangleOf_BeforeAnythingWasLaidOut_ThrowsSayingSo()
    {
        Assert.That(() => _tree.PixelRectangleOf(WidgetTree.Root), Throws.InstanceOf<InvalidOperationException>());
    }

    private static TableWidget TableFillingItsWidth() =>
        new(
            new WrittenRows(
                [
                    new string[4], new string[4], new string[4], new string[4],
                    new string[4], new string[4], new string[4], new string[4],
                ]),
            WideColumns,
            RowHeight,
            new FixedAdvanceFontFace(),
            6);

    private static (int[] Left, int[] Right) ColumnEdgesInPixels(TableWidget table, UiScale scale)
    {
        var left = new int[WideColumns.Length];
        var right = new int[WideColumns.Length];
        var cells = table.Cells;
        for (var column = 0; column < WideColumns.Length; column++)
        {
            var cell = scale.PixelsOf(cells[column].Rectangle);
            left[column] = cell.X;
            right[column] = cell.X + cell.Width;
        }

        return (left, right);
    }

    private LaidOutRect[] RectanglesOfTheScreen() =>
        [
            _tree.RectangleOf(WidgetTree.Root),
            _tree.RectangleOf(_screen),
            _tree.RectangleOf(_sidebar),
            _tree.RectangleOf(_header),
            _tree.RectangleOf(_body),
            _tree.RectangleOf(_tableWidget),
        ];

    private void AssertWithinOnePixel(int widget, UiScale scale)
    {
        var logical = _tree.RectangleOf(widget);
        var pixels = _tree.PixelRectangleOf(widget);
        var ratio = (double)scale.Numerator / scale.Denominator;

        Assert.That(pixels.X, Is.EqualTo(logical.X * ratio).Within(1.0), $"widget {widget} left");
        Assert.That(pixels.Y, Is.EqualTo(logical.Y * ratio).Within(1.0), $"widget {widget} top");
        Assert.That(
            pixels.X + pixels.Width, Is.EqualTo((logical.X + logical.Width) * ratio).Within(1.0),
            $"widget {widget} right");
        Assert.That(
            pixels.Y + pixels.Height, Is.EqualTo((logical.Y + logical.Height) * ratio).Within(1.0),
            $"widget {widget} bottom");
    }
}
