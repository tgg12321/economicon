// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

/// <summary>
/// What a laid-out table writes to a frame of a draw list: the header strip, then the rows it laid out.
/// </summary>
public sealed partial class TableWidget
{
    /// <summary>
    /// Writes what the laid-out table draws into <paramref name="list"/>, after everything already in it: the
    /// header of every column and its name, then a background quad and a box quad for every visible cell and
    /// one glyph run per cell that has text, in position then column order. Nothing is read from the source
    /// and no text is laid out again, so a frame that draws without laying out costs only the writing.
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
        var quads = (RowsLaidOut * (1 + columns)) + _headerBoxes.Length;
        var runs = (RowsLaidOut * columns) + _headers.Length;
        var glyphs = (RowsLaidOut * columns * CellText.CharactersPerCell) + HeaderGlyphCount();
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

        WriteTheHeaders(list, tints);
        WriteQuads(list, tints, columns);
        WriteGlyphRuns(list, tints, columns);
    }

    /// <summary>
    /// Where a row's background is drawn: across every column from the row's first cell, which is also the
    /// part of the table a click on that row lands in.
    /// </summary>
    private LaidOutRect RowBackgroundOf(LaidOutCell firstCellOfTheRow) =>
        new(firstCellOfTheRow.Rectangle.X, firstCellOfTheRow.Rectangle.Y, _rowWidth, RowHeight);

    /// <summary>
    /// Every row's background, then that row's cell boxes: the boxes are drawn over the background, and the
    /// quads of one row are together so that a drawer can batch them. The picked row's quads are all in its
    /// own colour, background and boxes alike, because the boxes tile the background exactly: a tint on the
    /// background alone would never reach a pixel.
    /// </summary>
    private void WriteQuads(UiDrawList list, TableTints tints, int columns)
    {
        for (var row = 0; row < RowsLaidOut; row++)
        {
            var first = _cells[row * columns];
            var picked = first.Row == SelectedRow;
            list.AddQuad(RowBackgroundOf(first), picked ? tints.SelectedRow : tints.RowBackground);
            for (var column = 0; column < columns; column++)
            {
                list.AddQuad(
                    _cells[(row * columns) + column].Rectangle,
                    picked ? tints.SelectedRow : tints.CellBox);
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

            list.AddGlyphRun(
                laidOut.Rectangle,
                _cellText.PixelSize,
                laidOut.Row == SelectedRow ? tints.SelectedRowText : tints.Text,
                glyphs);
        }
    }
}
