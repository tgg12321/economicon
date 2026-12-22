// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

/// <summary>
/// A table of a row source, laid out as cells of a fixed height in columns of caller-given widths, each with
/// its value as text. Only the rows the area shows are laid out, so a source of ten thousand rows costs the
/// same as one of fifty.
/// </summary>
public sealed class TableWidget
{
    /// <summary>
    /// Rows beyond the area's own: the row scrolled part way out at the top and the one part way in at the
    /// bottom. The cell buffer holds this many extra rows so that scrolling never grows it.
    /// </summary>
    private const int RowsBeyondTheArea = 2;

    private readonly int[] _columnWidths;
    private readonly CellText _cellText;

    /// <summary>How wide a whole row is: what a row's background quad spans.</summary>
    private readonly int _rowWidth;
    private LaidOutCell[] _cells = [];
    private int _cellCount;
    private int _firstRowLaidOut;

    /// <summary>A table of these rows, in these columns, with every row this high, in this face.</summary>
    /// <param name="rows">Where the cells read their values; one width per column of it.</param>
    /// <param name="columnWidths">The width of each column in logical units, in column order.</param>
    /// <param name="rowHeight">The height of every row in logical units.</param>
    /// <param name="face">The face every cell's text is laid out in.</param>
    /// <param name="pixelSize">The pixel size that text is laid out at.</param>
    public TableWidget(
        RowSource rows, ReadOnlySpan<int> columnWidths, int rowHeight, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rowHeight);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pixelSize, TextLayout.LargestPixelSize);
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
        _cellText = new CellText(rows, face, pixelSize);
        foreach (var width in _columnWidths)
        {
            _rowWidth += width;
        }
    }

    /// <summary>The characters one cell's text can hold; a longer value is cut to it.</summary>
    public static int CharactersPerCell => CellText.CharactersPerCell;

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
    /// How many of the cells the last layout laid out it read and wrote the text of again, because the source
    /// reported their row changed and the value really did move, or because the row had just come into view.
    /// A frame that neither scrolls nor hears of a change rebuilds none of them.
    /// </summary>
    public int CellTextsRebuilt => _cellText.Rebuilt;

    /// <summary>
    /// The cells the last layout produced, in row then column order. The span is the table's own buffer: the
    /// next layout writes over it.
    /// </summary>
    public ReadOnlySpan<LaidOutCell> Cells => _cells.AsSpan(0, _cellCount);

    /// <summary>
    /// The text of a cell the last layout laid out, in invariant culture. The span is the table's own buffer:
    /// the next layout writes over it.
    /// </summary>
    /// <param name="cell">A cell of <see cref="Cells"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The last layout did not lay that cell out.</exception>
    public ReadOnlySpan<char> TextOf(LaidOutCell cell)
    {
        ThrowIfNotLaidOut(cell);
        return _cellText.TextOf(cell.Row, cell.Column);
    }

    /// <summary>
    /// The glyphs of a cell's text, placed from the top left corner of <see cref="LaidOutCell.Rectangle"/>:
    /// a glyph's x grows right from the cell's left edge and its y is the baseline it sits on, measured down
    /// from the cell's top edge. They are the cell's own, so scrolling the cell does not move them.
    /// </summary>
    /// <param name="cell">A cell of <see cref="Cells"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The last layout did not lay that cell out.</exception>
    public ReadOnlySpan<LaidOutGlyph> GlyphsOf(LaidOutCell cell)
    {
        ThrowIfNotLaidOut(cell);
        return _cellText.GlyphsOf(cell.Row, cell.Column);
    }

    /// <summary>
    /// Whether the last layout wrote this cell's text again, rather than keeping the text it already had.
    /// </summary>
    /// <param name="cell">A cell of <see cref="Cells"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The last layout did not lay that cell out.</exception>
    public bool WasRebuilt(LaidOutCell cell)
    {
        ThrowIfNotLaidOut(cell);
        return _cellText.WasRebuilt(cell.Row, cell.Column);
    }

    /// <summary>
    /// Writes what the laid-out table draws into <paramref name="list"/>, after everything already in it: a
    /// background quad and a box quad for every visible cell, then one glyph run per cell that has text, in
    /// row then column order. Nothing is read from the source and no text is laid out again, so a frame that
    /// draws without laying out costs only the writing.
    /// </summary>
    /// <param name="list">The caller's draw list, with room for what this table needs.</param>
    /// <param name="tints">The colours to draw in; a table has none of its own.</param>
    /// <exception cref="ArgumentException">The list has too little room left for what the table draws.</exception>
    public void WriteDrawList(UiDrawList list, TableTints tints)
    {
        ArgumentNullException.ThrowIfNull(list);
        var columns = _columnWidths.Length;
        if (columns == 0)
        {
            return;
        }

        // Room for every kind is checked before anything is written, so a list too small for a table leaves
        // no half-written frame behind. Glyphs are counted at the most a cell can hold, which is what the
        // table's own buffers are sized at, so the check needs no look at the text.
        var quads = RowsLaidOut * (1 + columns);
        var runs = RowsLaidOut * columns;
        var glyphs = runs * CellText.CharactersPerCell;
        if (list.RoomForQuads < quads || list.RoomForGlyphRuns < runs || list.RoomForGlyphs < glyphs)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The draw list has room for {0} more quads, {1} more glyph runs and {2} more glyphs, "
                        + "and this table needs {3}, {4} and {5}.",
                    list.RoomForQuads,
                    list.RoomForGlyphRuns,
                    list.RoomForGlyphs,
                    quads,
                    runs,
                    glyphs),
                nameof(list));
        }

        WriteQuads(list, tints, columns);
        WriteGlyphRuns(list, tints, columns);
    }

    /// <summary>
    /// Lays the visible rows out in <paramref name="area"/>, which is where the tree put the table. Cell
    /// rectangles are in the tree's coordinates, so a drawer needs nothing but the cell.
    /// </summary>
    internal void LayOut(LaidOutRect area)
    {
        var columns = _columnWidths.Length;
        var rowSlots = (area.Height / RowHeight) + RowsBeyondTheArea;
        EnsureRoomFor(rowSlots * columns);
        _cellText.EnsureRoomFor(rowSlots);
        _cellText.StartLayout();

        ScrollOffset = ClampedToTheSource(area.Height);

        var bottom = area.Y + area.Height;
        var cells = 0;
        var rows = 0;
        var firstRow = ScrollOffset / RowHeight;
        _firstRowLaidOut = firstRow;
        for (var row = firstRow; row < Rows.RowCount; row++)
        {
            var y = area.Y + ((row - firstRow) * RowHeight) - (ScrollOffset % RowHeight);
            if (y >= bottom)
            {
                break;
            }

            var x = area.X;
            var mustReread = _cellText.MustReread(row);
            for (var column = 0; column < columns; column++)
            {
                _cells[cells++] = new LaidOutCell(
                    row,
                    column,
                    new LaidOutRect(x, y, _columnWidths[column], RowHeight),
                    mustReread ? _cellText.Reread(row, column) : _cellText.WidthOf(row, column),
                    y + _cellText.Ascent);
                x += _columnWidths[column];
            }

            rows++;
        }

        _cellCount = cells;
        RowsLaidOut = rows;
    }

    /// <summary>
    /// Every row's background, then that row's cell boxes: the boxes are drawn over the background, and the
    /// quads of one row are together so that a drawer can batch them.
    /// </summary>
    private void WriteQuads(UiDrawList list, TableTints tints, int columns)
    {
        for (var row = 0; row < RowsLaidOut; row++)
        {
            var first = _cells[row * columns].Rectangle;
            list.AddQuad(new LaidOutRect(first.X, first.Y, _rowWidth, RowHeight), tints.RowBackground);
            for (var column = 0; column < columns; column++)
            {
                list.AddQuad(_cells[(row * columns) + column].Rectangle, tints.CellBox);
            }
        }
    }

    /// <summary>
    /// One run per cell that has glyphs, placed from the cell's top left corner, because a glyph's own y
    /// already holds the baseline it sits on inside its cell.
    /// </summary>
    private void WriteGlyphRuns(UiDrawList list, TableTints tints, int columns)
    {
        for (var cell = 0; cell < RowsLaidOut * columns; cell++)
        {
            var laidOut = _cells[cell];
            var glyphs = _cellText.GlyphsOf(laidOut.Row, laidOut.Column);
            if (glyphs.Length == 0)
            {
                continue;
            }

            list.AddGlyphRun(
                laidOut.Rectangle.X, laidOut.Rectangle.Y, _cellText.PixelSize, tints.Text, glyphs);
        }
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

    /// <summary>
    /// Refuses a cell the last layout did not produce, whose slot now holds another row's text. Cheap because
    /// the laid-out rows are one run: the row a cell reads is either inside it or not in the buffers at all.
    /// </summary>
    private void ThrowIfNotLaidOut(LaidOutCell cell)
    {
        if (cell.Row < _firstRowLaidOut
            || cell.Row >= _firstRowLaidOut + RowsLaidOut
            || cell.Column < 0
            || cell.Column >= _columnWidths.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(cell),
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The last layout laid out {0} rows from row {1}, so it did not lay out row {2}, column {3}.",
                    RowsLaidOut,
                    _firstRowLaidOut,
                    cell.Row,
                    cell.Column));
        }
    }

    private void EnsureRoomFor(int cells)
    {
        if (_cells.Length < cells)
        {
            _cells = new LaidOutCell[cells];
        }
    }
}
