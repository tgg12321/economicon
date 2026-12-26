// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

// The rows a copied screen carries for every widget whose content is rows: the page of them the caller asked
// for, each cell read straight from the widget's own source and formatted exactly as the cell drawn on screen
// is. Nothing here lays a row out, so asking for a page past the rows on show leaves the screen where it is.
public sealed partial class ScreenCopy
{
    /// <summary>How many rows of one widget a copy holds when the caller asks for no row limit of its own.</summary>
    public const int DefaultRowLimit = 50;

    /// <summary>
    /// The most rows of one widget a copy holds. Past the rows any screen of this repo lays out at once, so
    /// that the rows on show always fit in one answer and only a page of a long source has to be paged.
    /// </summary>
    public const int LargestRowLimit = 500;

    /// <summary>
    /// Asks every widget whose content is rows for the rows its last layout laid out, which is what a reader
    /// that wants to see what is on the screen asks for. Any row from zero up asks for that page of the
    /// widget's own order instead, read from its source without laying a row out.
    /// </summary>
    public const int TheRowsOnShow = -1;

    private CopiedCell[] _cells = [];
    private int[] _rowNumbers = [];
    private int _cellCount;
    private int _rowCount;

    /// <summary>The most rows of any one widget this copy was allowed to hold.</summary>
    public int RowLimit { get; private set; }

    /// <summary>
    /// Whether the widget at <paramref name="at"/> holds rows at all, which tells a table or a list apart
    /// from a widget whose content is not rows even when its source happens to hold none.
    /// </summary>
    public bool HasRows(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _widgets[at].HasRows;
    }

    /// <summary>
    /// How many rows the widget at <paramref name="at"/> shows in all, however few of them this copy holds,
    /// and none for a widget whose content is not rows.
    /// </summary>
    public int RowTotalOf(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _widgets[at].RowTotal;
    }

    /// <summary>How many of that widget's rows this copy holds, which is at most <see cref="RowLimit"/>.</summary>
    public int RowsHeldOf(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _widgets[at].RowsHeld;
    }

    /// <summary>
    /// Which of that widget's rows this copy's run starts at, counted in the order the widget shows them.
    /// </summary>
    public int FirstRowOf(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _widgets[at].FirstRow;
    }

    /// <summary>
    /// The row the next copy of that widget's rows should start at, or none when this copy reached its last
    /// row. What every other bounded answer of this engine reports its next page by.
    /// </summary>
    public int? NextRowOf(int at)
    {
        ThrowIfNotInThisCopy(at);
        ref var copied = ref _widgets[at];
        return copied.FirstRow + copied.RowsHeld < copied.RowTotal
            ? copied.FirstRow + copied.RowsHeld
            : null;
    }

    /// <summary>How many columns each of that widget's rows holds, and none for a widget without rows.</summary>
    public int ColumnCountOf(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _widgets[at].ColumnCount;
    }

    /// <summary>
    /// The number the source gives the row this copy holds at <paramref name="row"/>, which is not where the
    /// widget shows it: a sorted table shows the source's rows in another order, and what a widget reports as
    /// its picked row is one of these numbers.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">This copy holds no such row of that widget.</exception>
    public int RowNumberOf(int at, int row)
    {
        ThrowIfNotARowOfThisCopy(at, row);
        return _rowNumbers[_widgets[at].RowAt + row];
    }

    /// <summary>
    /// Whether the rows this copy holds of that widget are the ones its last layout laid out and drew, which
    /// are the only ones <see cref="CellHoldsItsWholeText"/> can answer for. False for a page of rows read
    /// past the ones on show and for a widget whose content is not rows.
    /// </summary>
    public bool RowsAreTheOnesDrawn(int at)
    {
        ThrowIfNotInThisCopy(at);
        return _widgets[at].RowsAreTheOnesDrawn;
    }

    /// <summary>
    /// Whether that cell is drawn with its whole value inside its own column. A value wider than its column is
    /// cut at the column's edge, and how wide the text came out is the one thing about a table a reader of the
    /// screen cannot work out for itself.
    /// </summary>
    /// <param name="at">The widget in this copy.</param>
    /// <param name="row">The row of that widget's run this copy holds.</param>
    /// <param name="column">A column of that widget's rows.</param>
    /// <exception cref="InvalidOperationException">
    /// This copy holds rows of that widget its last layout did not lay out, so nothing measured their text.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// This copy holds no such row of that widget, or its rows have no such column.
    /// </exception>
    public bool CellHoldsItsWholeText(int at, int row, int column)
    {
        ThrowIfNotARowOfThisCopy(at, row);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, _widgets[at].ColumnCount);
        if (!_widgets[at].RowsAreTheOnesDrawn)
        {
            throw new InvalidOperationException(
                $"The rows this copy holds of widget {at} are not the ones its last layout laid out, so "
                + "nothing measured their text against their columns.");
        }

        return _cells[_widgets[at].CellAt + (row * _widgets[at].ColumnCount) + column].Fits;
    }

    /// <summary>
    /// One cell of one row this copy holds, as the same invariant text the cell drawn on screen reads.
    /// </summary>
    /// <param name="at">The widget in this copy.</param>
    /// <param name="row">The row of that widget's run this copy holds.</param>
    /// <param name="column">A column of that widget's rows.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// This copy holds no such row of that widget, or its rows have no such column.
    /// </exception>
    public ReadOnlySpan<char> CellOf(int at, int row, int column)
    {
        ThrowIfNotARowOfThisCopy(at, row);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, _widgets[at].ColumnCount);
        ref var cell = ref _cells[
            _widgets[at].CellAt + (row * _widgets[at].ColumnCount) + column];
        return _text.AsSpan(cell.TextAt, cell.TextLength);
    }

    // Takes the page of a widget's rows this copy was asked for, reading each cell's value straight from the
    // source: nothing is laid out, so a page past the rows on screen costs the source's own reads and leaves
    // what the screen shows exactly where it is.
    private void CopyTheRows(WidgetTree tree, int widget, int at, int fromRow)
    {
        // A copy writes over the widgets the last one held, so what this widget carries is cleared whatever
        // its kind turns out to be: a button where a table stood must not read as holding that table's rows.
        ref var copied = ref _widgets[at];
        copied.HasRows = false;
        copied.RowTotal = 0;
        copied.RowsHeld = 0;
        copied.FirstRow = 0;
        copied.ColumnCount = 0;
        copied.RowsAreTheOnesDrawn = false;

        var rows = tree.RowsOf(widget);
        if (rows.Source is not { } source)
        {
            return;
        }

        var total = rows.Order.Length;
        var first = fromRow == TheRowsOnShow ? rows.FirstLaidOut : fromRow;
        var held = fromRow == TheRowsOnShow
            ? Math.Min(rows.LaidOut, RowLimit)
            : Math.Clamp(total - first, 0, RowLimit);
        var columns = source.ColumnCount;
        EnsureRoomForRows(held, columns);

        // The run of rows is one span of the widget's order, so the whole of it was laid out if its ends were.
        var drawn = held > 0
            && columns > 0
            && rows.CellsWereLaidOutAt(first)
            && rows.CellsWereLaidOutAt(first + held - 1);

        copied.HasRows = true;
        copied.RowTotal = total;
        copied.FirstRow = Math.Min(first, total);
        copied.RowsHeld = held;
        copied.ColumnCount = columns;
        copied.RowAt = _rowCount;
        copied.CellAt = _cellCount;
        copied.RowsAreTheOnesDrawn = drawn;
        TakeTheCellsOf(rows, source, first, held, columns, drawn);
    }

    // Every cell of the run of rows the copy settled on, read straight from the source and formatted exactly
    // as the cell on screen is, with whether its column holds the whole of it where the layout measured that.
    private void TakeTheCellsOf(
        in WidgetRows rows, RowSource source, int first, int held, int columns, bool drawn)
    {
        for (var row = 0; row < held; row++)
        {
            var sourceRow = rows.Order[first + row];
            _rowNumbers[_rowCount++] = sourceRow;
            for (var column = 0; column < columns; column++)
            {
                TakeACell(
                    source,
                    sourceRow,
                    column,
                    rows.PlacesOf(column),
                    drawn && rows.CellHoldsItsWholeText(first + row, column));
            }
        }
    }

    // One cell's value, formatted into the copy's own character buffer. Room is taken for the longest a cell
    // can be and given back once the value is written, so a cell costs one run and no scratch of its own.
    private void TakeACell(RowSource source, int row, int column, int decimalPlaces, bool fits)
    {
        var at = RoomFor(CellText.CharactersPerCell);
        var written = CellText.Written(
            source, row, column, _text.AsSpan(at, CellText.CharactersPerCell), decimalPlaces);
        _written = at + written;

        ref var cell = ref _cells[_cellCount++];
        cell.TextAt = at;
        cell.TextLength = written;
        cell.Fits = fits;
    }

    private void EnsureRoomForRows(int rows, int columns)
    {
        if (_rowNumbers.Length < _rowCount + rows)
        {
            Array.Resize(ref _rowNumbers, Math.Max(_rowCount + rows, _rowNumbers.Length * 2));
        }

        if (_cells.Length < _cellCount + (rows * columns))
        {
            Array.Resize(ref _cells, Math.Max(_cellCount + (rows * columns), _cells.Length * 2));
        }
    }

    private void ThrowIfNotARowOfThisCopy(int at, int row)
    {
        ThrowIfNotInThisCopy(at);
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, _widgets[at].RowsHeld);
    }

    internal static void ThrowIfNotARowLimit(int rowLimit)
    {
        if (rowLimit is < 1 or > LargestRowLimit)
        {
            throw new ArgumentOutOfRangeException(
                nameof(rowLimit),
                rowLimit,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "A limit of {0} rows is outside the 1 to {1} one widget of a copied screen holds.",
                    rowLimit,
                    LargestRowLimit));
        }
    }
}
