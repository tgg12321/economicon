// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

/// <summary>
/// The order a table shows its source's rows in, as a permutation of the source's own row numbers: the source
/// is never reordered, so sorting is the table's state and two tables can sort the same rows differently.
/// </summary>
internal sealed class RowOrder
{
    /// <summary>The column of a table that has not been sorted, which shows the source's own row order.</summary>
    internal const int SourceOrder = -1;

    private readonly RowSource _rows;

    /// <summary>Source row numbers in display order; the first <see cref="_rowCount"/> entries are the order.</summary>
    private int[] _order = [];

    /// <summary>Where a merge holds the two runs it reads while it writes the merged run back over them.</summary>
    private int[] _merging = [];

    /// <summary>One sort key per row. A <c>Fixed64</c> compares by its raw value, so this covers both kinds.</summary>
    private long[] _numbers = [];

    /// <summary>One row's text per slot of <see cref="CellText.CharactersPerCell"/> characters, with its length.</summary>
    private char[] _texts = [];
    private int[] _textLengths = [];

    /// <summary>The row count the order was last built for, or <c>-1</c> before there was an order at all.</summary>
    private int _rowCount = -1;

    internal RowOrder(RowSource rows) => _rows = rows;

    /// <summary>The column the order is sorted by, or <see cref="SourceOrder"/> if it has not been sorted.</summary>
    internal int SortedColumn { get; private set; } = SourceOrder;

    internal SortDirection SortedDirection { get; private set; }

    /// <summary>
    /// The source's row numbers in display order, built again first if the source has gained or lost rows
    /// since the last call, so a caller never reads an order shorter or longer than the source.
    /// </summary>
    /// <summary>
    /// How many times the order has been built, which tells a table its rows may show in another order.
    /// Compared for equality, so a count that wrapped still reads as another ordering.
    /// </summary>
    internal int Orderings { get; private set; }

    internal ReadOnlySpan<int> Current()
    {
        if (_rowCount != _rows.RowCount)
        {
            Build(reuseTheOrder: false);
        }

        return _order.AsSpan(0, _rowCount);
    }

    /// <summary>Orders the rows by one of the source's columns.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The source has no such column.</exception>
    internal void SortBy(int column, SortDirection direction)
    {
        if (column < 0 || column >= _rows.ColumnCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(column),
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The source has {0} columns, so it has no column {1}.",
                    _rows.ColumnCount,
                    column));
        }

        // Sorting the same column the same way again starts from an order whose rows are mostly still in
        // place, and a merge skips every run that is already in order; on another column or direction that
        // order is worse than the source's own (the measurements in progress.md, T6).
        var reuseTheOrder = column == SortedColumn
            && direction == SortedDirection
            && _rowCount == _rows.RowCount;

        SortedColumn = column;
        SortedDirection = direction;
        Build(reuseTheOrder);
    }

    private void Build(bool reuseTheOrder)
    {
        unchecked
        {
            Orderings++;
        }

        var rowCount = _rows.RowCount;
        EnsureRoomFor(rowCount);
        if (!reuseTheOrder)
        {
            for (var row = 0; row < rowCount; row++)
            {
                _order[row] = row;
            }
        }

        _rowCount = rowCount;
        if (SortedColumn == SourceOrder || rowCount < 2)
        {
            return;
        }

        var sign = SortedDirection == SortDirection.Ascending ? 1 : -1;
        var order = _order.AsSpan(0, rowCount);
        var merging = _merging.AsSpan(0, rowCount);
        if (_rows.KindOf(SortedColumn) == ColumnKind.Text)
        {
            ReadTheTextKeys(rowCount);
            MergeSort(order, merging, new ByText(_texts, _textLengths, sign));
        }
        else
        {
            ReadTheNumberKeys(rowCount);
            MergeSort(order, merging, new ByNumber(_numbers, sign));
        }
    }

    /// <summary>
    /// How long an array that has to hold <paramref name="rowCount"/> rows is made: twice what it holds now,
    /// or the row count where that is more. A source the sim grows a row at a time is laid out every frame,
    /// so an array sized to the row count exactly would be built again on every one of them.
    /// </summary>
    private static int RoomFor(int rowCount, int length) => int.Max(rowCount, length * 2);

    private void EnsureRoomFor(int rowCount)
    {
        if (_order.Length < rowCount)
        {
            // The order's own length is _rowCount, so the room past it holds nothing a caller can read.
            var room = RoomFor(rowCount, _order.Length);
            _order = new int[room];
            _merging = new int[room];
        }
    }

    private void ReadTheNumberKeys(int rowCount)
    {
        if (_numbers.Length < rowCount)
        {
            _numbers = new long[RoomFor(rowCount, _numbers.Length)];
        }

        if (_rows.KindOf(SortedColumn) == ColumnKind.Whole)
        {
            for (var row = 0; row < rowCount; row++)
            {
                _numbers[row] = _rows.Whole(row, SortedColumn);
            }
        }
        else
        {
            for (var row = 0; row < rowCount; row++)
            {
                _numbers[row] = _rows.FixedPoint(row, SortedColumn).Raw;
            }
        }
    }

    /// <summary>
    /// Copies every row's text out before sorting, because the span a source answers with stays valid only
    /// until the next read: a comparison cannot hold two rows' text at once. Text is kept to the characters a
    /// cell shows, so two values alike that far sort as a tie, as they also look alike in the table.
    /// </summary>
    private void ReadTheTextKeys(int rowCount)
    {
        if (_textLengths.Length < rowCount)
        {
            var room = RoomFor(rowCount, _textLengths.Length);
            _texts = new char[room * CellText.CharactersPerCell];
            _textLengths = new int[room];
        }

        for (var row = 0; row < rowCount; row++)
        {
            var text = _rows.Text(row, SortedColumn);
            var length = Math.Min(text.Length, CellText.CharactersPerCell);
            text[..length].CopyTo(_texts.AsSpan(row * CellText.CharactersPerCell, length));
            _textLengths[row] = length;
        }
    }

    /// <summary>
    /// A stable merge sort of the order, with <paramref name="merging"/> as the scratch each merge reads from.
    /// Hand-written because every comparer the framework's sorts take allocates, and a sort on the frame path
    /// may allocate nothing (the measurements in progress.md, T6).
    /// </summary>
    private static void MergeSort<TComparer>(Span<int> order, Span<int> merging, TComparer comparer)
        where TComparer : IComparer<int>
    {
        if (order.Length < 2)
        {
            return;
        }

        var half = order.Length / 2;
        MergeSort(order[..half], merging[..half], comparer);
        MergeSort(order[half..], merging[half..], comparer);
        if (comparer.Compare(order[half - 1], order[half]) <= 0)
        {
            // The two runs already follow one another, so merging them would only copy them back in place.
            return;
        }

        order.CopyTo(merging);
        var left = 0;
        var right = half;
        var next = 0;
        while (left < half && right < order.Length)
        {
            order[next++] = comparer.Compare(merging[right], merging[left]) < 0
                ? merging[right++]
                : merging[left++];
        }

        while (left < half)
        {
            order[next++] = merging[left++];
        }

        while (right < order.Length)
        {
            order[next++] = merging[right++];
        }
    }

    /// <summary>Rows by one number key each, ties broken by the row number.</summary>
    /// <param name="keys">One key per row, read before the sort.</param>
    /// <param name="sign">1 to put the smallest key first, -1 to put the largest first.</param>
    private readonly struct ByNumber(long[] keys, int sign) : IComparer<int>
    {
        public int Compare(int left, int right)
        {
            var order = sign * keys[left].CompareTo(keys[right]);

            // Ties break on the row number, ascending whichever way the column is sorted, so that the result
            // is a total order and does not depend on the order the sort started from.
            return order != 0 ? order : left.CompareTo(right);
        }
    }

    /// <summary>Rows by one text key each, compared character by character, ties broken by the row number.</summary>
    /// <param name="keys">Every row's text, one slot of <see cref="CellText.CharactersPerCell"/> each.</param>
    /// <param name="lengths">How much of each row's slot is its text.</param>
    /// <param name="sign">1 to put the first text in ordinal order first, -1 to put the last first.</param>
    private readonly struct ByText(char[] keys, int[] lengths, int sign) : IComparer<int>
    {
        public int Compare(int left, int right)
        {
            var order = sign * TextOf(left).SequenceCompareTo(TextOf(right));
            return order != 0 ? order : left.CompareTo(right);
        }

        private ReadOnlySpan<char> TextOf(int row) =>
            keys.AsSpan(row * CellText.CharactersPerCell, lengths[row]);
    }
}
