// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// What the keyboard does inside a table: the arrows and the page keys move which row is picked and which
/// column the keyboard is in, scrolling the table until the row they reached is one the box shows, and above
/// the first row they reach the strip of headers, where activating sorts by the column the keyboard is on.
/// </summary>
/// <remarks>
/// Rows are moved through in the order the table shows them, not the source's, so arrows down a sorted table
/// follow what the player sees. The row itself is what is kept (<see cref="SelectedRow"/>), so sorting the
/// table again leaves the keyboard on the same row wherever that row has moved to.
/// </remarks>
public sealed partial class TableWidget
{
    /// <summary>Where <see cref="FocusedPosition"/> sits while the keyboard is above the first row.</summary>
    private const int OnTheHeaders = -1;

    /// <summary>The box the last layout left the rows in, under the headers: what a page is measured by.</summary>
    private LaidOutRect _rowsBox;

    /// <summary>
    /// The column the keyboard is in, which the left and right arrows move and which activating the table
    /// sorts by while <see cref="HeaderIsFocused"/>. The first column until something moves it.
    /// </summary>
    public int FocusedColumn { get; private set; }

    /// <summary>
    /// Whether the keyboard is on the strip of headers rather than on a row, which is where moving up from
    /// the first row of a table that has headers leaves it, and where activating sorts.
    /// </summary>
    public bool HeaderIsFocused { get; private set; }

    /// <summary>
    /// Answers one navigation action while the table holds the focus, and whether the table took it: a table
    /// of one column and no headers - which is what a list is - leaves the sideways arrows and activating to
    /// whoever asked, because it has neither another column to reach nor a header to sort by.
    /// </summary>
    internal bool Navigate(NavigationAction action) => action switch
    {
        NavigationAction.MoveUp => MoveByRows(-1),
        NavigationAction.MoveDown => MoveByRows(1),
        NavigationAction.MoveUpAPage => MoveByRows(-RowsAPage()),
        NavigationAction.MoveDownAPage => MoveByRows(RowsAPage()),
        NavigationAction.MoveToTheFirst => MoveToPosition(0),
        NavigationAction.MoveToTheLast => MoveToPosition(Rows.RowCount - 1),
        NavigationAction.MoveLeft => MoveAcross(-1),
        NavigationAction.MoveRight => MoveAcross(1),
        NavigationAction.Activate => SortByTheFocusedHeader(),
        _ => false,
    };

    /// <summary>
    /// Where the keyboard is among the rows the table shows, or <see cref="OnTheHeaders"/> while it is on
    /// the strip above them or on no row at all. The row is what the table keeps, so its position is looked
    /// for in the order the table shows; an unsorted table shows the source's own order, where the two are
    /// the same number and nothing is looked for.
    /// </summary>
    private int FocusedPosition
    {
        get
        {
            if (HeaderIsFocused || _selectedRow == NoRow)
            {
                return OnTheHeaders;
            }

            if (SortedColumn == SourceOrder)
            {
                return _selectedRow;
            }

            var order = _order.Current();
            for (var position = 0; position < order.Length; position++)
            {
                if (order[position] == _selectedRow)
                {
                    return position;
                }
            }

            return OnTheHeaders;
        }
    }

    /// <summary>The rows the box shows whole, which is what a page key moves by; never fewer than one.</summary>
    private int RowsAPage() => Math.Max(1, _rowsBox.Height / RowHeight);

    /// <summary>
    /// Moves the keyboard by so many rows and answers that the table took the key. Moves stop at the ends
    /// rather than wrapping, as a list on every desktop does, and the first row's neighbour above is the
    /// strip of headers on a table that has one. With nothing picked at all the first row is where any move
    /// lands, so a player who tabs onto a table and presses a key sees it start at the top.
    /// </summary>
    private bool MoveByRows(int rows)
    {
        if (Rows.RowCount == 0)
        {
            return true;
        }

        var from = FocusedPosition;
        if (from == OnTheHeaders && !HeaderIsFocused)
        {
            return MoveToPosition(0);
        }

        var first = _headers.Length == 0 ? 0 : OnTheHeaders;
        return MoveToPosition(Math.Clamp(from + rows, first, Rows.RowCount - 1));
    }

    /// <summary>
    /// Puts the keyboard on one position of the order the table shows, or on the headers for anything above
    /// the first row, and scrolls until the row it reached is one the box shows.
    /// </summary>
    private bool MoveToPosition(int position)
    {
        if (Rows.RowCount == 0)
        {
            return true;
        }

        if (position <= OnTheHeaders)
        {
            HeaderIsFocused = true;
            _selectedRow = NoRow;
            return true;
        }

        var shown = Math.Min(position, Rows.RowCount - 1);
        HeaderIsFocused = false;
        _selectedRow = _order.Current()[shown];
        ScrollToShow(shown);
        return true;
    }

    /// <summary>
    /// Brings a position inside the box the rows were last laid out in: up to bring it down into view, down
    /// to bring it up, and to the row itself where no layout has measured a box yet. The offset the next
    /// layout clamps is the one this leaves, so a table scrolled past its end still lands on the last row.
    /// </summary>
    private void ScrollToShow(int position)
    {
        var top = (long)position * RowHeight;
        if (_rowsBox.Height <= 0 || top < ScrollOffset)
        {
            ScrollOffset = (int)Math.Min(top, int.MaxValue);
            return;
        }

        var bottom = top + RowHeight;
        if (bottom > ScrollOffset + (long)_rowsBox.Height)
        {
            ScrollOffset = (int)Math.Min(bottom - _rowsBox.Height, int.MaxValue);
        }
    }

    /// <summary>
    /// Moves the keyboard one column sideways, stopping at the ends. A table of one column has nowhere to
    /// go and leaves the key alone, which is what lets the sideways arrows out of a list.
    /// </summary>
    private bool MoveAcross(int columns)
    {
        if (_columnWidths.Length <= 1)
        {
            return false;
        }

        FocusedColumn = Math.Clamp(FocusedColumn + columns, 0, _columnWidths.Length - 1);
        return true;
    }

    /// <summary>
    /// Sorts by the header the keyboard is on, the same way a click on that header does. A table whose
    /// keyboard is on a row, and one with no headers at all, leaves activating to whoever asked.
    /// </summary>
    private bool SortByTheFocusedHeader()
    {
        if (!HeaderIsFocused || _headers.Length == 0)
        {
            return false;
        }

        SortByTheHeader(FocusedColumn);
        return true;
    }
}
