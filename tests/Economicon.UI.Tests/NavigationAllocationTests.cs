// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What navigating costs on the frame path: a key held down arrives as the system's own repeats, so a move
/// inside a list, a strip of tabs or a table of ten thousand rows must not touch the heap however long a
/// player holds an arrow, nor must the layout that follows it.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class NavigationAllocationTests
{
    private const int Rows = 10_000;
    private const int RowHeight = 24;
    private const int AreaWidth = 2560;
    private const int AreaHeight = 1440;
    private const int PixelSize = 8;
    private const int WarmUpMoves = 64;
    private const int MeasuredMoves = 1_024;

    private static readonly int[] ColumnWidths = [320, 320, 320];
    private static readonly string[] Headers = ["good", "stock", "price"];
    private static readonly string[] TabHeaders = ["goods", "trade"];

    private WidgetTree _tree = null!;
    private TableWidget _table = null!;
    private int _tableWidget;
    private int _listWidget;
    private int _tabsWidget;

    [SetUp]
    public void BuildTheScreen()
    {
        _tree = new WidgetTree();
        var face = new FixedAdvanceFontFace();
        _table = new TableWidget(new ReadRows(Rows, 3), ColumnWidths, RowHeight, face, PixelSize, Headers);
        _tableWidget = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Table), new WidgetLayout { Grow = 1 }, _table);
        _listWidget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.List),
            new WidgetLayout { Grow = 1 },
            new ListWidget(new ReadRows(Rows, 1), RowHeight, face, PixelSize));
        _tabsWidget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Tabs),
            new WidgetLayout { Grow = 1 },
            new TabsWidget(TabHeaders, RowHeight, 4, face, PixelSize));
        _tree.Add(_tabsWidget, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Grow = 1 });
        _tree.Add(_tabsWidget, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Grow = 1 });

        _tree.LayOut(AreaWidth, AreaHeight);
    }

    /// <summary>
    /// A down arrow held through a whole table and back up again, with the layout that answers each move, so
    /// the measured frames really scroll the table and lay the rows out again rather than standing still.
    /// </summary>
    [Test]
    public void Navigate_ADownArrowHeldThroughATableOfTenThousandRows_AllocatesNothingPerFrame()
    {
        _tree.Focus(_tableWidget);

        var allocated = Allocation.Measure(WarmUpMoves, MeasuredMoves, _ => MoveAndLayOutTheTable());

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void Navigate_ADownArrowHeldThroughAListOfTenThousandRows_AllocatesNothingPerFrame()
    {
        _tree.Focus(_listWidget);

        var allocated = Allocation.Measure(
            WarmUpMoves,
            MeasuredMoves,
            _ =>
            {
                _tree.Navigate(NavigationAction.MoveDown);
                _tree.LayOut(AreaWidth, AreaHeight);
            });

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void Navigate_ASidewaysArrowHeldOnAStripOfTabs_AllocatesNothingPerFrame()
    {
        _tree.Focus(_tabsWidget);

        var allocated = Allocation.Measure(
            WarmUpMoves,
            MeasuredMoves,
            _ =>
            {
                _tree.Navigate(NavigationAction.MoveRight);
                _tree.LayOut(AreaWidth, AreaHeight);
            });

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void Navigate_TabHeldRoundAScreenOfEveryKindTheKeyboardReaches_AllocatesNothingPerFrame()
    {
        var allocated = Allocation.Measure(
            WarmUpMoves,
            MeasuredMoves,
            _ =>
            {
                _tree.Navigate(NavigationAction.FocusTheNext);
                _tree.LayOut(AreaWidth, AreaHeight);
            });

        Assert.That(allocated, Is.Zero);
    }

    /// <summary>
    /// The page keys and the ends of a sorted table, where the place of the picked row is looked for in the
    /// order the table shows rather than read off the row number.
    /// </summary>
    [Test]
    public void Navigate_PageKeysAndTheEndsOfASortedTable_AllocatesNothingPerFrame()
    {
        _table.SortBy(1, SortDirection.Descending);
        _tree.Focus(_tableWidget);

        var allocated = Allocation.Measure(
            WarmUpMoves,
            MeasuredMoves,
            move =>
            {
                _tree.Navigate(ThePageKeyFor(move));
                _tree.LayOut(AreaWidth, AreaHeight);
            });

        Assert.That(allocated, Is.Zero);
    }

    // Four keys in turn, so the measured frames cover a page each way and both ends of the table.
    private static NavigationAction ThePageKeyFor(int move) => (move % 4) switch
    {
        0 => NavigationAction.MoveDownAPage,
        1 => NavigationAction.MoveUpAPage,
        2 => NavigationAction.MoveToTheLast,
        _ => NavigationAction.MoveToTheFirst,
    };

    // Down to the end of the table and back up, so the moves keep scrolling instead of resting on the last
    // row once the first thousand of them have reached it.
    private void MoveAndLayOutTheTable()
    {
        _tree.Navigate(
            _table.SelectedRow == Rows - 1 ? NavigationAction.MoveToTheFirst : NavigationAction.MoveDown);
        _tree.LayOut(AreaWidth, AreaHeight);
    }

    /// <summary>
    /// A source of a fixed size whose values come from the row, so nothing it answers with grows with it.
    /// </summary>
    private sealed class ReadRows(int rowCount, int columnCount) : RowSource
    {
        public override int RowCount => rowCount;

        public override int ColumnCount => columnCount;

        protected override ColumnKind KindOfColumn(int column) => column switch
        {
            0 => ColumnKind.Text,
            1 => ColumnKind.Whole,
            _ => ColumnKind.FixedPoint,
        };

        protected override ReadOnlySpan<char> TextOf(int row, int column) => "good";

        protected override long WholeOf(int row, int column) => row;

        protected override Fixed64 FixedPointOf(int row, int column) => Fixed64.FromRaw(row);
    }
}
