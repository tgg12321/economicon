// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Scrolling and sorting a screen by widget ID with no window anywhere: wheel notches turned over a widget as
/// a real wheel's frame reports them, a column header pressed through the pointer so the table sorts itself,
/// and each reason one of the two is refused.
/// </summary>
[TestFixture]
internal sealed class ScrollingAndSortingByIdTests
{
    private const int Screen = 100;
    private const int PixelSize = 2;
    private const int RowHeight = 20;
    private const int PageHeight = 40;
    private const int ContentHeight = 120;
    private const int Step = 10;
    private const long Frame = 7;
    private const long At = 1_000;

    private static readonly int[] ColumnWidths = [40, 40];
    private static readonly string[] Headers = ["name", "price"];
    private static readonly string[] Names = ["cloth", "ale", "iron"];
    private static readonly long[] Prices = [30, 50, 10];
    private static readonly int[] ByPriceSmallestFirst = [2, 0, 1];
    private static readonly int[] ByPriceLargestFirst = [1, 0, 2];

    private WidgetTree _tree = null!;
    private ScreenCopy _copy = null!;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _tree.Restyle(Themes.Resolved(
            Themes.Style(WidgetTree.Scroll, $"\"wheelStep\": {{ \"pixels\": {Step} }}"),
            Themes.Style(WidgetTree.List, $"\"wheelStep\": {{ \"pixels\": {Step} }}"),
            Themes.Style(WidgetTree.Table, $"\"wheelStep\": {{ \"pixels\": {Step} }}")));
        _copy = new ScreenCopy();
    }

    private static IFontFace Face => new FixedAdvanceFontFace();

    [Test]
    public void Scroll_AScrollContainerById_MovesItsContentAndShowsTheOffsetInTheNextTree()
    {
        var page = AddAPage();
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.ScrollBy("page", -2, At), Is.EqualTo(InputRefusal.None));
            Assert.That(_tree.ScrollOffsetOf(page), Is.EqualTo(2 * Step));
            Assert.That(TheStateOf(page), Does.Contain("scrollOffset=20"));
        });
    }

    [Test]
    public void Scroll_AWidgetInsideAScrollContainer_ScrollsTheContainerAroundIt()
    {
        var page = AddAPage();
        _tree.LayOut(Screen, Screen);

        // The wheel walks up from what it is over, as a real wheel does, so a notch over the content inside a
        // page scrolls that page.
        Assert.Multiple(() =>
        {
            Assert.That(_tree.ScrollBy("inside", -1, At), Is.EqualTo(InputRefusal.None));
            Assert.That(_tree.ScrollOffsetOf(page), Is.EqualTo(Step));
        });
    }

    [Test]
    public void Scroll_AListById_MovesTheRowsItShows()
    {
        var list = AddAList();
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.ScrollBy("rows", -1, At), Is.EqualTo(InputRefusal.None));
            Assert.That(list.ScrollOffset, Is.EqualTo(Step));
        });
    }

    [Test]
    public void Scroll_ATableById_MovesTheRowsItShows()
    {
        var table = AddATable(Headers);
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.ScrollBy("goods", -1, At), Is.EqualTo(InputRefusal.None));
            Assert.That(table.ScrollOffset, Is.EqualTo(Step));
        });
    }

    [Test]
    public void Scroll_AScrollContainerAlreadyAtItsTop_ReachesItAndLeavesItWhereItIs()
    {
        var page = AddAPage();
        _tree.LayOut(Screen, Screen);

        // The wheel reached the widget; a container at the end the wheel turns towards simply has nowhere to
        // go, which is what a player's wheel does there too.
        Assert.Multiple(() =>
        {
            Assert.That(_tree.ScrollBy("page", 3, At), Is.EqualTo(InputRefusal.None));
            Assert.That(_tree.ScrollOffsetOf(page), Is.Zero);
        });
    }

    [Test]
    public void Scroll_AButtonWithNothingScrollingAroundIt_RefusesBecauseNothingThereTakesAWheel()
    {
        AddAButton("save");
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.ScrollBy("save", -1, At), Is.EqualTo(InputRefusal.TakesNoWheel));
    }

    [Test]
    public void Scroll_AWidgetTheChosenTabDoesNotShow_RefusesAsHidden()
    {
        AddTabsHoldingAPage();
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.ScrollBy("second", -1, At), Is.EqualTo(InputRefusal.Hidden));
    }

    [Test]
    public void Scroll_AnIdTheScreenDoesNotHave_RefusesAsNoSuchWidget()
    {
        AddAPage();
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.ScrollBy("ghost", -1, At), Is.EqualTo(InputRefusal.NoSuchWidget));
    }

    [Test]
    public void Scroll_AListAScrollContainerHasClippedOutOfSight_RefusesAsCovered()
    {
        var page = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Height = RowHeight });
        _tree.Add(page, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = RowHeight });
        _tree.Add(
            page,
            _tree.KindFor(WidgetTree.List),
            new WidgetLayout { Height = RowHeight * 2 },
            TheList(),
            id: "rows");
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.ScrollBy("rows", -1, At), Is.EqualTo(InputRefusal.Covered));
    }

    [Test]
    public void SortBy_ATablesColumnById_PutsTheRowsItReportsInThatColumnsOrder()
    {
        var table = AddATable(Headers);
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.SortBy("goods", 1, At), Is.EqualTo(InputRefusal.None));
            Assert.That(table.SortedColumn, Is.EqualTo(1));
            Assert.That(table.SortedDirection, Is.EqualTo(SortDirection.Ascending));
            Assert.That(table.SortedRows.ToArray(), Is.EqualTo(ByPriceSmallestFirst));
            Assert.That(TheStateOf(_tree.WidgetOf("goods")), Does.Contain("sortedColumn=1"));
        });
    }

    [Test]
    public void SortBy_TheSameColumnASecondTime_TurnsTheOrderRound()
    {
        var table = AddATable(Headers);
        _tree.LayOut(Screen, Screen);
        _ = _tree.SortBy("goods", 1, At);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.SortBy("goods", 1, At + 1), Is.EqualTo(InputRefusal.None));
            Assert.That(table.SortedDirection, Is.EqualTo(SortDirection.Descending));
            Assert.That(table.SortedRows.ToArray(), Is.EqualTo(ByPriceLargestFirst));
        });
    }

    [Test]
    public void SortBy_ATableBuiltWithoutHeaders_RefusesBecauseNoColumnHeaderCanBePressed()
    {
        AddATable([]);
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.SortBy("goods", 1, At), Is.EqualTo(InputRefusal.TakesNoSort));
    }

    [Test]
    public void SortBy_AListWhoseRowsHaveNoHeaderAtAll_RefusesBecauseNoColumnHeaderCanBePressed()
    {
        AddAList();
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.SortBy("rows", 0, At), Is.EqualTo(InputRefusal.TakesNoSort));
    }

    [Test]
    public void SortBy_AColumnTheTableDoesNotHave_SaysWhichWidgetAndHowManyColumnsItHas()
    {
        AddATable(Headers);
        _tree.LayOut(Screen, Screen);

        var thrown = Assert.Throws<ArgumentOutOfRangeException>(
            () => _tree.SortBy("goods", Headers.Length, At));

        Assert.Multiple(() =>
        {
            Assert.That(thrown!.Message, Does.Contain("goods"));
            Assert.That(
                thrown.Message, Does.Contain(Headers.Length.ToString(CultureInfo.InvariantCulture)));
        });
    }

    [Test]
    public void SortBy_AnIdTheScreenDoesNotHave_RefusesAsNoSuchWidget()
    {
        AddATable(Headers);
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.SortBy("ghost", 0, At), Is.EqualTo(InputRefusal.NoSuchWidget));
    }

    /// <summary>
    /// A tabs widget shows a strip of headers a press chooses a tab by, exactly as a table shows a strip of
    /// column headers a press sorts by, so the one input that presses a header by index reaches both. Without
    /// it a screen's tabs could be chosen only by a pointer at coordinates, which an agent driving a screen it
    /// cannot see has none of (work/m5-sample-screen, T2).
    /// </summary>
    [Test]
    public void SortBy_ATabStripsSecondHeaderById_ChoosesThatTabAndShowsItInTheNextTree()
    {
        var tabs = AddATabStrip();
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.SortBy("sheets", 1, At), Is.EqualTo(InputRefusal.None));
            Assert.That(_tree.StateOf<TabsWidget>(tabs).Chosen, Is.EqualTo(1));
            Assert.That(TheStateOf(tabs), Does.Contain("chosen=1"));
        });
    }

    [Test]
    public void SortBy_ATabTheStripDoesNotHave_SaysWhichWidgetAndHowManyHeadersItHas()
    {
        AddATabStrip();
        _tree.LayOut(Screen, Screen);

        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => _tree.SortBy("sheets", 2, At));

        Assert.Multiple(() =>
        {
            Assert.That(thrown!.Message, Does.Contain("sheets"));
            Assert.That(thrown.Message, Does.Contain(2.ToString(CultureInfo.InvariantCulture)));
        });
    }

    [Test]
    public void SortBy_ATableTheChosenTabDoesNotShow_RefusesAsHidden()
    {
        var tabs = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Tabs),
            new WidgetLayout { Grow = 1 },
            new TabsWidget(["one", "two"], RowHeight, PixelSize, Face, PixelSize));
        _tree.Add(tabs, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Grow = 1 });
        _tree.Add(
            tabs, _tree.KindFor(WidgetTree.Table), new WidgetLayout { Grow = 1 }, TheTable(Headers), id: "goods");
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.SortBy("goods", 0, At), Is.EqualTo(InputRefusal.Hidden));
    }

    private static TableWidget TheTable(string[] headers) =>
        new(new WrittenRows([Names, Prices]), ColumnWidths, RowHeight, Face, PixelSize, headers);

    private static ListWidget TheList() =>
        new(new WrittenRows([Names]), RowHeight, Face, PixelSize);

    // A page forty tall holding content three times as high, so it has somewhere to scroll to.
    private int AddAPage()
    {
        var page = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Scroll),
            new WidgetLayout { Height = PageHeight },
            null,
            id: "page");
        _tree.Add(
            page, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = ContentHeight }, null, id: "inside");
        return page;
    }

    private void AddAButton(string id) =>
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Grow = 1 },
            new ButtonWidget(id, Face, PixelSize),
            id: id);

    private void AddTabsHoldingAPage()
    {
        var tabs = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Tabs),
            new WidgetLayout { Grow = 1 },
            new TabsWidget(["one", "two"], RowHeight, PixelSize, Face, PixelSize));
        _tree.Add(tabs, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Grow = 1 });
        var second = _tree.Add(tabs, _tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Grow = 1 });
        _tree.Add(
            second, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = ContentHeight }, null, id: "second");
    }

    // A list shorter than its own rows, so the rows have somewhere to scroll to inside it.
    private ListWidget AddAList()
    {
        var list = TheList();
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.List),
            new WidgetLayout { Height = RowHeight * 2 },
            list,
            id: "rows");
        return list;
    }

    // A strip of two headers, each with a container of its own, which is what a layout file's tabs widget
    // holds: one child per header, in header order.
    private int AddATabStrip()
    {
        var tabs = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Tabs),
            new WidgetLayout { Grow = 1 },
            new TabsWidget(["one", "two"], RowHeight, PixelSize, Face, PixelSize),
            id: "sheets");
        _tree.Add(tabs, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Grow = 1 });
        _tree.Add(tabs, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Grow = 1 });
        return tabs;
    }

    private TableWidget AddATable(string[] headers)
    {
        var table = TheTable(headers);
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Height = RowHeight * 2 },
            table,
            id: "goods");
        return table;
    }

    private string TheStateOf(int widget)
    {
        _copy.Take(_tree, Frame);
        return Fields.Of(_copy, widget);
    }
}
