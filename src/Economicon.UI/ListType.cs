// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

/// <summary>
/// The <c>engine:list</c> kind: the rows of one <see cref="ListWidget"/> that its box reaches, each across
/// the whole width of the list, in the colours of the style of its kind and class, with the row the pointer
/// picked in that style's accent.
/// </summary>
internal sealed class ListType() : WidgetType(WidgetTree.List)
{
    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip)
    {
        var rows = tree.StateOf<ListWidget>(widget);
        rows.LayOut(tree.ContentBoxOf(widget), clip);
        return rows.RowTextsRebuilt;
    }

    protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
    {
        var rows = tree.StateOf<ListWidget>(widget);
        ThrowIfThereIsNoRoom(list, rows.RowsLaidOut);

        ref readonly var style = ref tree.StyleOf(widget);
        var picked = style.Accent ?? NeutralLook.SelectedRow;
        var behindARow = style.Surface ?? NeutralLook.RowBackground;
        var ink = style.Foreground ?? NeutralLook.Text;
        list.AddQuad(tree.RectangleOf(widget), style.Background ?? NeutralLook.Background);
        foreach (var row in rows.RowsShown)
        {
            var box = rows.RectangleOf(row);
            list.AddQuad(box, row.Row == rows.SelectedRow ? picked : behindARow);
            var glyphs = rows.GlyphsOf(row);
            if (glyphs.Length > 0)
            {
                list.AddGlyphRun(box, rows.PixelSize, ink, glyphs);
            }
        }
    }

    // A click on a list picks a row, so the list answers the pointer rather than letting the click fall
    // through to the container behind it, whether or not the click lands on a row.
    /// <summary>
    /// Reports the row the list has picked, as a row of its source and not a place on the screen, how many
    /// rows that source holds, and where the rows are scrolled to.
    /// </summary>
    protected internal override void WriteState(WidgetTree tree, int widget, ReportedState state)
    {
        var list = tree.StateOf<ListWidget>(widget);
        state.Write("selectedRow", list.SelectedRow);
        state.Write("rowCount", list.Rows.RowCount);
        state.Write("scrollOffset", list.ScrollOffset);
    }

    protected internal override bool TakesPointer(WidgetTree tree, int widget) => true;

    // One stop of the keyboard's own, not one per row: the arrow keys move through the rows inside it.
    protected internal override bool TakesFocus(WidgetTree tree, int widget) => true;

    protected internal override void Clicked(WidgetTree tree, int widget, PointerFrame frame) =>
        tree.StateOf<ListWidget>(widget).SelectTheRowAt(tree, frame.XInPixels, frame.YInPixels);

    protected internal override bool Navigate(WidgetTree tree, int widget, NavigationAction action) =>
        tree.StateOf<ListWidget>(widget).Navigate(action);

    protected internal override bool TakeTheWheel(
        WidgetTree tree, int widget, int notches, int stepInLogicalUnits) =>
        tree.StateOf<ListWidget>(widget).TakeTheWheel(notches, stepInLogicalUnits);

    protected internal override bool Scrolls(WidgetTree tree, int widget) => true;

    protected internal override WidgetRows RowsOf(WidgetTree tree, int widget) =>
        tree.StateOf<ListWidget>(widget).TheRowsItShows();

    protected internal override bool StartLayout(WidgetTree tree, int widget)
    {
        var rows = tree.StateOf<ListWidget>(widget);
        rows.StartLayout();
        return rows.MustLayOutAgain();
    }

    protected internal override void MakeStale(WidgetTree tree, int widget) =>
        tree.StateOf<ListWidget>(widget).MakeEverythingStale();

    // Room for every kind is checked before anything is written, so a list too long for the list leaves no
    // half-written frame behind. Glyphs are counted at the most a row can hold, which is what the buffers
    // behind the rows are sized at, so the check needs no look at the text.
    private static void ThrowIfThereIsNoRoom(UiDrawList list, int rowsLaidOut)
    {
        var quads = 1 + rowsLaidOut;
        var glyphs = rowsLaidOut * TableWidget.CharactersPerCell;
        if (list.RoomForQuads >= quads && list.RoomForGlyphRuns >= rowsLaidOut && list.RoomForGlyphs >= glyphs)
        {
            return;
        }

        throw new ArgumentException(
            string.Format(
                CultureInfo.InvariantCulture,
                "The draw list has room for {0} more quads, {1} more glyph runs and {2} more glyphs, and this "
                    + "list needs {3}, {4} and {5}.",
                list.RoomForQuads,
                list.RoomForGlyphRuns,
                list.RoomForGlyphs,
                quads,
                rowsLaidOut,
                glyphs),
            nameof(list));
    }
}
