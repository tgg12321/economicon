// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// Where a table's rows are scrolled to and how a wheel moves them. Presentation state of the table's own:
/// the source keeps its rows where they are, so two tables over one source scroll apart.
/// </summary>
public sealed partial class TableWidget
{
    /// <summary>
    /// How far the rows are scrolled up, in logical units, so a table can stop between two rows. Presentation
    /// state: it is the table's, not the source's. Any value may be set; the next layout clamps it to what the
    /// source and the area allow, so a caller that scrolls by a row a frame, or a source that shrank under a
    /// table scrolled to its end, never has to find the last valid offset itself.
    /// </summary>
    public int ScrollOffset { get; set; }

    /// <summary>
    /// The furthest <see cref="ScrollOffset"/> the last layout found the source and the area allowed, which
    /// is zero for a source shorter than the area. The next layout clamps the offset to it in any case; the
    /// wheel reads it to tell a table with somewhere left to go from one at its end.
    /// </summary>
    public int ScrollLimit { get; private set; }

    /// <summary>
    /// Takes the wheel if the rows can still move the way it turned, and leaves it to whatever holds the
    /// table if they cannot, so a table scrolled to its bottom carries on scrolling the page it sits in. The
    /// range is the one the last layout found; the next layout clamps the offset to it in any case.
    /// </summary>
    /// <param name="notches">Notches away from the player, which move the rows back towards the first one.</param>
    /// <param name="stepInLogicalUnits">What one notch is worth, which comes from the looks of the frame.</param>
    /// <returns>Whether the table took the notches.</returns>
    internal bool TakeTheWheel(int notches, int stepInLogicalUnits)
    {
        var canScroll = notches > 0 ? ScrollOffset > 0 : ScrollOffset < ScrollLimit;
        if (!canScroll)
        {
            return false;
        }

        ScrollOffset -= notches * stepInLogicalUnits;
        return true;
    }

    /// <summary>
    /// The furthest the rows may be scrolled: the offset that puts the last row at the bottom of an area this
    /// tall, or none at all for a source shorter than the area.
    /// </summary>
    private int TheFurthestOffset(int areaHeight)
    {
        var furthest = ((long)Rows.RowCount * RowHeight) - areaHeight;
        return furthest <= 0 ? 0 : (int)Math.Min(furthest, int.MaxValue);
    }
}
