// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

/// <summary>
/// A table of a row source, laid out as cells of a fixed height in columns of caller-given widths. Only the
/// rows the area shows are laid out, so a source of ten thousand rows costs the same as one of fifty.
/// </summary>
public sealed class TableWidget
{
    /// <summary>
    /// Rows beyond the area's own: the row scrolled part way out at the top and the one part way in at the
    /// bottom. The cell buffer holds this many extra rows so that scrolling never grows it.
    /// </summary>
    private const int RowsBeyondTheArea = 2;

    private readonly int[] _columnWidths;
    private LaidOutCell[] _cells = [];
    private int _cellCount;
    private int _scrollOffset;

    /// <summary>A table of these rows, in these columns, with every row this high.</summary>
    /// <param name="rows">Where the cells read their values; one width per column of it.</param>
    /// <param name="columnWidths">The width of each column in logical units, in column order.</param>
    /// <param name="rowHeight">The height of every row in logical units.</param>
    public TableWidget(RowSource rows, ReadOnlySpan<int> columnWidths, int rowHeight)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rowHeight);
        if (columnWidths.Length != rows.ColumnCount)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The table was given {0} column widths for a source of {1} columns.",
                    columnWidths.Length,
                    rows.ColumnCount),
                nameof(columnWidths));
        }

        foreach (var width in columnWidths)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(width, nameof(columnWidths));
        }

        Rows = rows;
        RowHeight = rowHeight;
        _columnWidths = columnWidths.ToArray();
    }

    /// <summary>The rows the table shows.</summary>
    public RowSource Rows { get; }

    /// <summary>The height of every row in logical units.</summary>
    public int RowHeight { get; }

    /// <summary>
    /// How far the rows are scrolled up, in logical units, so a table can stop between two rows. Presentation
    /// state: it is the table's, not the source's.
    /// </summary>
    public int ScrollOffset
    {
        get => _scrollOffset;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _scrollOffset = value;
        }
    }

    /// <summary>
    /// The cells the last layout produced, in row then column order. The span is the table's own buffer: the
    /// next layout writes over it.
    /// </summary>
    public ReadOnlySpan<LaidOutCell> Cells => _cells.AsSpan(0, _cellCount);

    /// <summary>
    /// Lays the visible rows out in <paramref name="area"/>, which is where the tree put the table. Cell
    /// rectangles are in the tree's coordinates, so a drawer needs nothing but the cell.
    /// </summary>
    internal void LayOut(LaidOutRect area)
    {
        var columns = _columnWidths.Length;
        EnsureRoomFor(((area.Height / RowHeight) + RowsBeyondTheArea) * columns);

        var bottom = area.Y + area.Height;
        var cells = 0;
        for (var row = ScrollOffset / RowHeight; row < Rows.RowCount; row++)
        {
            var y = area.Y + (row * RowHeight) - ScrollOffset;
            if (y >= bottom)
            {
                break;
            }

            var x = area.X;
            for (var column = 0; column < columns; column++)
            {
                _cells[cells++] = new LaidOutCell(
                    row,
                    column,
                    new LaidOutRect(x, y, _columnWidths[column], RowHeight));
                x += _columnWidths[column];
            }
        }

        _cellCount = cells;
    }

    private void EnsureRoomFor(int cells)
    {
        if (_cells.Length < cells)
        {
            _cells = new LaidOutCell[cells];
        }
    }
}
