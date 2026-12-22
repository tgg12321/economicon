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
    /// state: it is the table's, not the source's. Any value may be set; the next layout clamps it to what the
    /// source and the area allow, so a caller that scrolls by a row a frame, or a source that shrank under a
    /// table scrolled to its end, never has to find the last valid offset itself.
    /// </summary>
    public int ScrollOffset { get; set; }

    /// <summary>
    /// How many rows the last layout laid cells out for. Never more than the rows the area shows plus the one
    /// part way out at each end, whatever the source's row count is.
    /// </summary>
    public int RowsLaidOut { get; private set; }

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

        ScrollOffset = ClampedToTheSource(area.Height);

        var bottom = area.Y + area.Height;
        var cells = 0;
        var rows = 0;
        var firstRow = ScrollOffset / RowHeight;
        for (var row = firstRow; row < Rows.RowCount; row++)
        {
            var y = area.Y + ((row - firstRow) * RowHeight) - (ScrollOffset % RowHeight);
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

            rows++;
        }

        _cellCount = cells;
        RowsLaidOut = rows;
    }

    /// <summary>
    /// The scroll offset brought inside the source: never above the first row, and never past the offset that
    /// puts the last row at the bottom of an area this tall. A source shorter than the area scrolls to its top.
    /// </summary>
    private int ClampedToTheSource(int areaHeight)
    {
        var furthest = (long)Rows.RowCount * RowHeight - areaHeight;
        return furthest <= 0 ? 0 : (int)Math.Clamp(ScrollOffset, 0L, furthest);
    }

    private void EnsureRoomFor(int cells)
    {
        if (_cells.Length < cells)
        {
            _cells = new LaidOutCell[cells];
        }
    }
}
