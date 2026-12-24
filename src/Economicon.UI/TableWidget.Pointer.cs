// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// What a table does about a click: a header sorts the table by its own column, and a row under the headers
/// is picked. Which row is picked is a row of the source, so a sort or a scroll leaves it where it is.
/// </summary>
public sealed partial class TableWidget
{
    /// <summary>What <see cref="SelectedRow"/> holds while no row is picked.</summary>
    public const int NoRow = -1;

    private int _selectedRow = NoRow;

    /// <summary>
    /// The row of the source a click picked, or <see cref="NoRow"/> when none is picked. A row, never a place
    /// on the screen: sorting and scrolling the table leave the same row picked, and a row the source no
    /// longer has is dropped by the next layout rather than drawn on another row's values. Presentation
    /// state: what is picked is never saved, hashed or sent to the simulation.
    /// </summary>
    public int SelectedRow => _selectedRow;

    /// <summary>Picks a row of the source, or <see cref="NoRow"/> for none.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The source has no such row.</exception>
    public void Select(int row)
    {
        if (row != NoRow)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(row);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, Rows.RowCount);
        }

        _selectedRow = row;
        HeaderIsFocused = false;
    }

    /// <summary>
    /// Answers a click at a point in the pixels of the last layout: a click on a header sorts by that column
    /// and leaves the picked row alone, and a click anywhere else picks the row drawn there, or no row at all
    /// where it lands past the last one.
    /// </summary>
    internal void ClickedAt(WidgetTree tree, int xInPixels, int yInPixels)
    {
        if (!SortByTheHeaderAt(tree, xInPixels, yInPixels))
        {
            SelectTheRowAt(tree, xInPixels, yInPixels);
        }
    }

    /// <summary>
    /// Drops the picked row when the source no longer reaches it, and picks nothing in its place: the row
    /// numbers a source keeps are its own, so a shorter source has lost the rows past its end and nothing can
    /// say which of the rest, if any, the one that went has become.
    /// </summary>
    internal void ForgetARowTheSourceNoLongerHas()
    {
        if (_selectedRow >= Rows.RowCount)
        {
            _selectedRow = NoRow;
        }
    }

    /// <summary>
    /// Picks the row drawn at a point, which is the row the pointer is really over because the rows are
    /// compared in the pixels the last layout left them in.
    /// </summary>
    private void SelectTheRowAt(WidgetTree tree, int xInPixels, int yInPixels)
    {
        foreach (var cell in Cells)
        {
            if (cell.Column == 0
                && tree.PixelsOf(RowBackgroundOf(cell)).Contains(xInPixels, yInPixels))
            {
                _selectedRow = cell.Row;
                HeaderIsFocused = false;
                return;
            }
        }

        _selectedRow = NoRow;
        HeaderIsFocused = false;
    }
}
