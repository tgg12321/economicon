// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What the keyboard does inside a table of ten thousand rows: the shape the budget is written against, so
/// every answer here is also the proof that reaching the last row of such a table still lays out only the
/// rows its box shows. Above the first row the keyboard reaches the strip of headers, where activating
/// sorts the table by the column it is on.
/// </summary>
[TestFixture]
internal sealed class TableNavigationTests
{
    private const int Rows = 10_000;
    private const int RowHeight = 24;
    private const int AreaWidth = 2560;
    private const int AreaHeight = 1440;
    private const int PixelSize = 8;

    /// <summary>The rows under the strip of headers, which is what a page key moves the keyboard by.</summary>
    private const int RowsShown = (AreaHeight - RowHeight) / RowHeight;

    private static readonly int[] ColumnWidths = [320, 320, 320];
    private static readonly string[] Headers = ["good", "stock", "price"];

    private CountedRows _rows = null!;
    private TableWidget _table = null!;
    private WidgetTree _tree = null!;
    private int _widget;

    [SetUp]
    public void BuildTheScreen()
    {
        _rows = new CountedRows(Rows);
        _table = new TableWidget(
            _rows, ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize, Headers);
        _tree = new WidgetTree();
        _widget = Trees.WithTable(_tree, _table);
        _tree.LayOut(AreaWidth, AreaHeight);
        _tree.Focus(_widget);
    }

    [Test]
    public void Navigate_MoveDownOnAFocusedTable_PicksTheFirstRow()
    {
        var answered = _tree.Navigate(NavigationAction.MoveDown);

        Assert.Multiple(() =>
        {
            Assert.That(answered, Is.EqualTo(_widget));
            Assert.That(_table.SelectedRow, Is.Zero);
            Assert.That(_table.HeaderIsFocused, Is.False);
        });
    }

    [Test]
    public void Navigate_MoveToTheLastOfTenThousandRows_PicksTheLastRowAndLaysItOutOnScreen()
    {
        _tree.Navigate(NavigationAction.MoveToTheLast);
        _tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_table.SelectedRow, Is.EqualTo(Rows - 1));
            Assert.That(TheRowsBoxHolds(TheRectangleOfThePickedRow()), Is.True);
        });
    }

    /// <summary>
    /// The count the budget is written against: a table reaching its ten-thousandth row lays out the rows
    /// its box shows and the one part way out at each end, and not one row more.
    /// </summary>
    [Test]
    public void Navigate_MoveToTheLastOfTenThousandRows_LaysOutOnlyTheRowsTheBoxShows()
    {
        var readBefore = _rows.ValuesRead;

        _tree.Navigate(NavigationAction.MoveToTheLast);
        _tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_table.RowsLaidOut, Is.LessThanOrEqualTo(RowsShown + 2));
            Assert.That(
                _rows.ValuesRead - readBefore,
                Is.LessThanOrEqualTo((RowsShown + 2) * ColumnWidths.Length),
                "the cells the layout after the move read");
        });
    }

    [Test]
    public void Navigate_ADownArrowHeldDownThroughAWholePage_PicksTheRowThatManyStepsOnAndShowsIt()
    {
        _tree.Navigate(NavigationAction.MoveDown);

        // One press and the system's own repeats of it, which arrive as one call each.
        for (var repeat = 0; repeat < RowsShown + 5; repeat++)
        {
            _tree.Navigate(NavigationAction.MoveDown);
        }

        _tree.LayOut(AreaWidth, AreaHeight);
        Assert.Multiple(() =>
        {
            Assert.That(_table.SelectedRow, Is.EqualTo(RowsShown + 5));
            Assert.That(TheRowsBoxHolds(TheRectangleOfThePickedRow()), Is.True);
            Assert.That(_table.RowsLaidOut, Is.LessThanOrEqualTo(RowsShown + 2));
        });
    }

    [Test]
    public void Navigate_MoveDownAPageOnATableOfTenThousandRows_MovesByTheRowsItsBoxShows()
    {
        _tree.Navigate(NavigationAction.MoveToTheFirst);

        _tree.Navigate(NavigationAction.MoveDownAPage);
        _tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_table.SelectedRow, Is.EqualTo(RowsShown));
            Assert.That(TheRowsBoxHolds(TheRectangleOfThePickedRow()), Is.True);
        });
    }

    [Test]
    public void Navigate_MoveUpAPageFromTheLastRow_ComesBackOneScreenfulAndShowsIt()
    {
        _tree.Navigate(NavigationAction.MoveToTheLast);
        _tree.LayOut(AreaWidth, AreaHeight);

        _tree.Navigate(NavigationAction.MoveUpAPage);
        _tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_table.SelectedRow, Is.EqualTo(Rows - 1 - RowsShown));
            Assert.That(TheRowsBoxHolds(TheRectangleOfThePickedRow()), Is.True);
        });
    }

    [Test]
    public void Navigate_MoveUpFromTheFirstRowOfATableWithHeaders_ReachesTheStripOfHeaders()
    {
        _tree.Navigate(NavigationAction.MoveToTheFirst);

        _tree.Navigate(NavigationAction.MoveUp);

        Assert.Multiple(() =>
        {
            Assert.That(_table.HeaderIsFocused, Is.True);
            Assert.That(_table.SelectedRow, Is.EqualTo(TableWidget.NoRow));
        });
    }

    [Test]
    public void Navigate_MoveDownFromTheStripOfHeaders_ComesBackToTheFirstRow()
    {
        _tree.Navigate(NavigationAction.MoveToTheFirst);
        _tree.Navigate(NavigationAction.MoveUp);

        _tree.Navigate(NavigationAction.MoveDown);

        Assert.Multiple(() =>
        {
            Assert.That(_table.HeaderIsFocused, Is.False);
            Assert.That(_table.SelectedRow, Is.Zero);
        });
    }

    [Test]
    public void Navigate_MoveRightOnAFocusedTable_MovesTheKeyboardToTheNextColumn()
    {
        var answered = _tree.Navigate(NavigationAction.MoveRight);

        Assert.Multiple(() =>
        {
            Assert.That(answered, Is.EqualTo(_widget));
            Assert.That(_table.FocusedColumn, Is.EqualTo(1));
        });
    }

    [Test]
    public void Navigate_MoveRightPastTheLastColumn_StaysOnTheLastColumn()
    {
        for (var press = 0; press < ColumnWidths.Length + 2; press++)
        {
            _tree.Navigate(NavigationAction.MoveRight);
        }

        Assert.That(_table.FocusedColumn, Is.EqualTo(ColumnWidths.Length - 1));
    }

    [Test]
    public void Navigate_MoveLeftFromTheFirstColumn_StaysOnIt()
    {
        _tree.Navigate(NavigationAction.MoveLeft);

        Assert.That(_table.FocusedColumn, Is.Zero);
    }

    [Test]
    public void Navigate_ActivateOnTheFocusedHeaderOfTheSecondColumn_SortsTheTableByThatColumn()
    {
        _tree.Navigate(NavigationAction.MoveToTheFirst);
        _tree.Navigate(NavigationAction.MoveUp);
        _tree.Navigate(NavigationAction.MoveRight);

        var answered = _tree.Navigate(NavigationAction.Activate);

        Assert.Multiple(() =>
        {
            Assert.That(answered, Is.EqualTo(_widget));
            Assert.That(_table.SortedColumn, Is.EqualTo(1));
            Assert.That(_table.SortedDirection, Is.EqualTo(SortDirection.Ascending));
        });
    }

    [Test]
    public void Navigate_ActivateTwiceOnTheSameFocusedHeader_TurnsTheSortRoundAsASecondClickDoes()
    {
        _tree.Navigate(NavigationAction.MoveToTheFirst);
        _tree.Navigate(NavigationAction.MoveUp);

        _tree.Navigate(NavigationAction.Activate);
        _tree.Navigate(NavigationAction.Activate);

        Assert.Multiple(() =>
        {
            Assert.That(_table.SortedColumn, Is.Zero);
            Assert.That(_table.SortedDirection, Is.EqualTo(SortDirection.Descending));
        });
    }

    [Test]
    public void Navigate_ActivateWhileTheKeyboardIsOnARow_IsLeftToTheHost()
    {
        _tree.Navigate(NavigationAction.MoveToTheFirst);

        var answered = _tree.Navigate(NavigationAction.Activate);

        Assert.Multiple(() =>
        {
            Assert.That(answered, Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(_table.SortedColumn, Is.EqualTo(TableWidget.SourceOrder));
        });
    }

    /// <summary>
    /// The row is what the keyboard keeps, not the place it sits in, so sorting under it leaves the same row
    /// picked and the arrows go on from wherever that row has moved to in the new order.
    /// </summary>
    [Test]
    public void Navigate_MoveDownAfterSortingTheTableTheOtherWayRound_StepsOnFromThePickedRowsNewPlace()
    {
        _table.SortBy(1, SortDirection.Descending);
        _tree.Navigate(NavigationAction.MoveToTheFirst);
        var first = _table.SelectedRow;

        _tree.Navigate(NavigationAction.MoveDown);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(Rows - 1), "the largest value is the first row of that order");
            Assert.That(_table.SelectedRow, Is.EqualTo(Rows - 2));
        });
    }

    [Test]
    public void Navigate_AClickOnAHeaderAndThenActivate_TurnsTheColumnTheClickSortedRoundAgain()
    {
        var header = _table.HeaderOf(1);
        _tree.ReportPointer(ClickAt(header.X + 1, header.Y + 1, down: true), WidgetLooks.Neutral);
        _tree.ReportPointer(ClickAt(header.X + 1, header.Y + 1, down: false), WidgetLooks.Neutral);

        _tree.Navigate(NavigationAction.Activate);

        Assert.Multiple(() =>
        {
            Assert.That(_table.SortedColumn, Is.EqualTo(1));
            Assert.That(_table.SortedDirection, Is.EqualTo(SortDirection.Descending));
        });
    }

    private static PointerFrame ClickAt(int x, int y, bool down) =>
        new(x, y) { WentDown = down, IsDown = down, WentUp = !down };

    /// <summary>Whether a row's rectangle is wholly inside the box the table's rows are laid out in.</summary>
    private bool TheRowsBoxHolds(LaidOutRect row)
    {
        var box = _tree.ContentBoxOf(_widget);
        var rows = box with { Y = box.Y + _table.HeaderHeight, Height = box.Height - _table.HeaderHeight };
        return row.X >= rows.X
            && row.Y >= rows.Y
            && row.X + row.Width <= rows.X + rows.Width
            && row.Y + row.Height <= rows.Y + rows.Height;
    }

    private LaidOutRect TheRectangleOfThePickedRow()
    {
        foreach (var cell in _table.Cells)
        {
            if (cell.Row == _table.SelectedRow && cell.Column == 0)
            {
                return cell.Rectangle;
            }
        }

        Assert.Fail("the picked row was not one of the rows the last layout laid out");
        return default;
    }

    /// <summary>
    /// A source that counts the cells read of it, so a test can hold a table to reading only the rows its
    /// box shows however far the keyboard has moved. Its values come from the row, so no array grows with it.
    /// </summary>
    private sealed class CountedRows(int rowCount) : RowSource
    {
        public override int RowCount => rowCount;

        public override int ColumnCount => 3;

        /// <summary>How many cell values the source has been asked for since it was built.</summary>
        public int ValuesRead { get; private set; }

        protected override ColumnKind KindOfColumn(int column) => column switch
        {
            0 => ColumnKind.Text,
            1 => ColumnKind.Whole,
            _ => ColumnKind.FixedPoint,
        };

        protected override ReadOnlySpan<char> TextOf(int row, int column)
        {
            ValuesRead++;
            return "good";
        }

        protected override long WholeOf(int row, int column)
        {
            ValuesRead++;
            return row;
        }

        protected override Fixed64 FixedPointOf(int row, int column)
        {
            ValuesRead++;
            return Fixed64.FromRaw(row);
        }
    }
}
