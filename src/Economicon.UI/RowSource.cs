// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The rows a table shows, read one cell at a time by row and column index so that a table holding ten
/// thousand rows reads only the few it has on screen. Game and mod code derives from this over whatever it
/// already holds; nothing is copied into the table.
/// </summary>
public abstract class RowSource
{
    /// <summary>
    /// How often each row has been reported changed. A table remembers the count it last built a row's text
    /// from, so a count that moved means the row's values may have moved with it. Counting rather than
    /// flagging means no reader clears another's news, however many tables read one source.
    /// </summary>
    private int[] _changeCounts = [];

    /// <summary>How many rows the source has right now.</summary>
    public abstract int RowCount { get; }

    /// <summary>How many columns every row has.</summary>
    public abstract int ColumnCount { get; }

    /// <summary>The kind of value the column holds, which decides how a table lays its cells out.</summary>
    public ColumnKind KindOf(int column)
    {
        ThrowIfNotAColumn(column);
        return KindOfColumn(column);
    }

    /// <summary>The characters in a cell of a <see cref="ColumnKind.Text"/> column.</summary>
    public ReadOnlySpan<char> Text(int row, int column)
    {
        ThrowIfNotACellOfKind(row, column, ColumnKind.Text);
        return TextOf(row, column);
    }

    /// <summary>The number in a cell of a <see cref="ColumnKind.Whole"/> column.</summary>
    public long Whole(int row, int column)
    {
        ThrowIfNotACellOfKind(row, column, ColumnKind.Whole);
        return WholeOf(row, column);
    }

    /// <summary>The number in a cell of a <see cref="ColumnKind.FixedPoint"/> column.</summary>
    public Fixed64 FixedPoint(int row, int column)
    {
        ThrowIfNotACellOfKind(row, column, ColumnKind.FixedPoint);
        return FixedPointOf(row, column);
    }

    /// <summary>
    /// How many times anything in this source has been reported changed, which lets a table skip a layout
    /// without reading a count per row. Compared for equality, so a count that wrapped still reads as changed.
    /// </summary>
    internal int Reports { get; private set; }

    /// <summary>
    /// How often the row has been reported changed, or zero for a row no report has ever covered. A widget
    /// over these rows, the engine's or a mod's, reads it to tell a row that moved from one that stood still.
    /// </summary>
    public int ChangeCountOf(int row) => row < _changeCounts.Length ? _changeCounts[row] : 0;

    /// <summary>
    /// Says that the values of <paramref name="rows"/> rows from <paramref name="firstRow"/> may have moved,
    /// so that a table over them builds their cells' text again instead of keeping what it has. Derived code
    /// calls this as it writes new values in; reporting a row whose value did not change costs only the
    /// comparison that finds that out.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The range is not inside the source's rows.</exception>
    protected void ReportChanged(int firstRow, int rows)
    {
        unchecked
        {
            Reports++;
        }

        ArgumentOutOfRangeException.ThrowIfNegative(firstRow);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
        var rowCount = RowCount;
        if (firstRow + (long)rows > rowCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(rows),
                rows,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Rows {0} to {1} were reported changed, but the source has {2} rows.",
                    firstRow,
                    firstRow + (long)rows - 1,
                    rowCount));
        }

        if (_changeCounts.Length < rowCount)
        {
            // Twice the length, or the row count where that is more: a source the sim grows a row at a time
            // reports a change every frame, and an array sized to the row count exactly would be built again
            // on every one of them. Rows the array grew into read as zero, which is what a table that has
            // never seen them expects, and Array.Resize leaves them so.
            Array.Resize(ref _changeCounts, int.Max(rowCount, _changeCounts.Length * 2));
        }

        for (var row = firstRow; row < firstRow + rows; row++)
        {
            // Unchecked so that a row reported changed two billion times keeps reading as changed rather
            // than throwing; a table compares counts for inequality, so wrapping past a count it saw is the
            // only miss, and that takes four billion reports between two layouts of the same row.
            unchecked
            {
                _changeCounts[row]++;
            }
        }
    }

    /// <summary>Answers the column's kind. The index is within the column count.</summary>
    protected abstract ColumnKind KindOfColumn(int column);

    /// <summary>
    /// Answers a text cell. The indices are within the counts and the column is a text column. The span
    /// must stay valid until the next read, so a source may answer into a buffer it reuses.
    /// </summary>
    protected abstract ReadOnlySpan<char> TextOf(int row, int column);

    /// <summary>Answers a whole-number cell. The indices are checked and the kind matches.</summary>
    protected abstract long WholeOf(int row, int column);

    /// <summary>Answers a fixed-point cell. The indices are checked and the kind matches.</summary>
    protected abstract Fixed64 FixedPointOf(int row, int column);

    private void ThrowIfNotACellOfKind(int row, int column, ColumnKind wanted)
    {
        if (row < 0 || row >= RowCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(row),
                row,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Row {0} is outside the source's {1} rows.",
                    row,
                    RowCount));
        }

        ThrowIfNotAColumn(column);

        var kind = KindOfColumn(column);
        if (kind != wanted)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Column {0} holds {1} values, not {2} ones.",
                    column,
                    kind,
                    wanted),
                nameof(column));
        }
    }

    private void ThrowIfNotAColumn(int column)
    {
        if (column < 0 || column >= ColumnCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(column),
                column,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Column {0} is outside the source's {1} columns.",
                    column,
                    ColumnCount));
        }
    }
}
