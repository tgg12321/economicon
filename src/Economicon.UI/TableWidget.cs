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
    private readonly RowOrder _order;

    /// <summary>How wide a whole row is: what a row's background quad spans.</summary>
    private readonly int _rowWidth;
    private LaidOutCell[] _cells = [];
    private int _cellCount;
    private int _firstPositionLaidOut;

    // What the table showed when it was last laid out, so that a layout in which none of it moved is skipped.
    private int _laidOutAtScrollOffset = -1;
    private int _laidOutAtRowCount = -1;
    private int _laidOutAtReports = -1;
    private int _laidOutAtOrderings = -1;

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
        _order = new RowOrder(rows);
        foreach (var width in _columnWidths)
        {
            _rowWidth += width;
        }
    }

    /// <summary>The characters one cell's text can hold; a longer value is cut to it.</summary>
    public static int CharactersPerCell => CellText.CharactersPerCell;

    /// <summary>The column of an unsorted table, which shows the source's rows in their own order.</summary>
    public static int SourceOrder => RowOrder.SourceOrder;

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
    /// The cells the last layout produced, in position then column order. The span is the table's own buffer:
    /// the next layout writes over it.
    /// </summary>
    public ReadOnlySpan<LaidOutCell> Cells => _cells.AsSpan(0, _cellCount);

    /// <summary>
    /// The column the table is sorted by, or <see cref="SourceOrder"/> while it has not been sorted.
    /// </summary>
    public int SortedColumn => _order.SortedColumn;

    /// <summary>Which way <see cref="SortedColumn"/> is sorted; ascending while the table is unsorted.</summary>
    public SortDirection SortedDirection => _order.SortedDirection;

    /// <summary>
    /// The source's row numbers in the order the table shows them, every row of the source and not only the
    /// visible ones. The span is the table's own buffer: the next sort writes over it.
    /// </summary>
    public ReadOnlySpan<int> SortedRows => _order.Current();

    /// <summary>
    /// Orders the rows the table shows by one of the source's columns. Presentation state: the source keeps
    /// its own row order, so two tables may sort the same rows differently. Rows tied on the column are left
    /// in the source's row order, whichever way the column is sorted, so the same values always come out in
    /// the same order. Values the source reports changed do not re-sort the table by themselves; call this
    /// again for an order over the new values.
    /// </summary>
    /// <param name="column">A column of <see cref="Rows"/>.</param>
    /// <param name="direction">Which way to sort it.</param>
    /// <exception cref="ArgumentOutOfRangeException">The source has no such column.</exception>
    public void SortBy(int column, SortDirection direction) => _order.SortBy(column, direction);

    /// <summary>
    /// The text of a cell the last layout laid out, in invariant culture. The span is the table's own buffer:
    /// the next layout writes over it.
    /// </summary>
    /// <param name="cell">A cell of <see cref="Cells"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The last layout did not lay that cell out.</exception>
    public ReadOnlySpan<char> TextOf(LaidOutCell cell)
    {
        ThrowIfNotLaidOut(cell);
        return _cellText.TextOf(cell.Position, cell.Column);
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
        return _cellText.GlyphsOf(cell.Position, cell.Column);
    }

    /// <summary>
    /// Whether the last layout wrote this cell's text again, rather than keeping the text it already had.
    /// </summary>
    /// <param name="cell">A cell of <see cref="Cells"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The last layout did not lay that cell out.</exception>
    public bool WasRebuilt(LaidOutCell cell)
    {
        ThrowIfNotLaidOut(cell);
        return _cellText.WasRebuilt(cell.Position, cell.Column);
    }

    /// <summary>
    /// Writes what the laid-out table draws into <paramref name="list"/>, after everything already in it: a
    /// background quad and a box quad for every visible cell, then one glyph run per cell that has text, in
    /// position then column order. Nothing is read from the source and no text is laid out again, so a frame that
    /// draws without laying out costs only the writing.
    /// </summary>
    /// <param name="list">The caller's draw list, with room for what this table needs.</param>
    /// <param name="tints">The colours to draw in; a table has none of its own.</param>
    /// <exception cref="ArgumentException">The list has too little room left for what the table draws.</exception>
    internal void WriteDrawList(UiDrawList list, TableTints tints)
    {
        ArgumentNullException.ThrowIfNull(list);
        list.ThrowIfNoFrameHasStarted();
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
    /// Starts a layout of the screen this table is on, whether or not the table itself is laid out in it, so
    /// that the counts of what was built report this layout and not the last one the table took part in.
    /// </summary>
    internal void StartLayout() => _cellText.StartLayout();

    /// <summary>
    /// Says that nothing this table built can be kept, however little its rows moved, so the next layout
    /// reads and lays out the text of every cell again.
    /// </summary>
    internal void MakeEverythingStale() => _cellText.MakeEverythingStale();

    /// <summary>
    /// Whether anything the table shows has moved since it was last laid out: its rows, the order they show
    /// in, or where it is scrolled to. Neither the area it sits in nor the clip over it is asked about here:
    /// the tree decides those, and calls this only to ask whether the table's own contents also moved.
    /// </summary>
    internal bool MustLayOutAgain() =>
        _laidOutAtScrollOffset != ScrollOffset
        || _laidOutAtRowCount != Rows.RowCount
        || _laidOutAtReports != Rows.Reports
        || _laidOutAtOrderings != _order.Orderings;

    /// <summary>
    /// Lays the visible rows out in <paramref name="area"/>, which is where the tree put the table. Cell
    /// rectangles are in the tree's coordinates, so a drawer needs nothing but the cell.
    /// </summary>
    internal void LayOut(LaidOutRect area, LaidOutRect clip)
    {
        // Only the part of the table its clip reaches is worked on, so a table in a container narrower or
        // shorter than itself costs what that container shows and not what the table's own box would hold.
        var shown = area.IntersectedWith(clip);
        var rowSlots = (shown.Height / RowHeight) + RowsBeyondTheArea;
        EnsureRoomFor(rowSlots * _columnWidths.Length);
        _cellText.EnsureRoomFor(rowSlots);

        ScrollOffset = ClampedToTheSource(area.Height);
        _cellCount = 0;
        _firstPositionLaidOut = 0;
        RowsLaidOut = 0;
        if (shown.Height > 0)
        {
            LayOutTheRowsShown(area, shown);
        }

        _laidOutAtScrollOffset = ScrollOffset;
        _laidOutAtRowCount = Rows.RowCount;
        _laidOutAtReports = Rows.Reports;
        _laidOutAtOrderings = _order.Orderings;
    }

    /// <summary>
    /// Lays out the rows the clip shows, from the first one it reaches: how far the area's top is hidden
    /// above the clip is scrolled away as far as the rows are concerned, so the rows above cost nothing.
    /// </summary>
    private void LayOutTheRowsShown(LaidOutRect area, LaidOutRect shown)
    {
        var columns = _columnWidths.Length;

        // Rows are walked in the order the table shows, which a source that gained or lost rows rebuilds.
        var order = _order.Current();
        var scrolled = ScrollOffset + shown.Y - area.Y;
        var bottom = shown.Y + shown.Height;
        var cells = 0;
        var rows = 0;
        var firstPosition = scrolled / RowHeight;
        _firstPositionLaidOut = firstPosition;
        for (var position = firstPosition; position < order.Length; position++)
        {
            var y = shown.Y + ((position - firstPosition) * RowHeight) - (scrolled % RowHeight);
            if (y >= bottom)
            {
                break;
            }

            var row = order[position];
            var x = area.X;
            var mustReread = _cellText.MustReread(position, row);
            for (var column = 0; column < columns; column++)
            {
                _cells[cells++] = new LaidOutCell(
                    position,
                    row,
                    column,
                    new LaidOutRect(x, y, _columnWidths[column], RowHeight),
                    mustReread
                        ? _cellText.Reread(position, row, column)
                        : _cellText.WidthOf(position, column),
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
            var glyphs = _cellText.GlyphsOf(laidOut.Position, laidOut.Column);
            if (glyphs.Length == 0)
            {
                continue;
            }

            list.AddGlyphRun(laidOut.Rectangle, _cellText.PixelSize, tints.Text, glyphs);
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
    /// the laid-out positions are one run: a cell's position is either inside it or not in the buffers at all.
    /// </summary>
    private void ThrowIfNotLaidOut(LaidOutCell cell)
    {
        if (cell.Position < _firstPositionLaidOut
            || cell.Position >= _firstPositionLaidOut + RowsLaidOut
            || cell.Column < 0
            || cell.Column >= _columnWidths.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(cell),
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The last layout laid out {0} rows from position {1}, so it did not lay out position {2}, "
                        + "column {3}.",
                    RowsLaidOut,
                    _firstPositionLaidOut,
                    cell.Position,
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
