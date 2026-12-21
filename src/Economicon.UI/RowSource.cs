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
