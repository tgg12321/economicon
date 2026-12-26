// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;

namespace Economicon.UI;

/// <summary>
/// The <c>engine:list</c> kind: the rows of one <see cref="ListWidget"/> that its box reaches, each across
/// the whole width of the list, in the colours of the style of its kind and class, with the row the pointer
/// picked in that style's accent.
/// </summary>
internal sealed class ListType() : WidgetType(WidgetTree.List)
{
    // The field a fault about the rows' height points at, as a layout file writes it.
    private const string RowHeightField = "rowHeight";

    private const string BindingField = "binding";

    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip)
    {
        var rows = tree.StateOf<ListWidget>(widget);
        rows.LayOut(tree.ContentBoxOf(widget), clip, tree.Face);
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
    protected internal override BoundKind? ShowsBoundValue => BoundKind.Rows;

    // Always one: a list shows the one column its rows have, so rows of several are a table's.
    protected internal override int? ColumnsShown(WidgetDef written) => 1;

    protected internal override WidgetFields FieldsItReads => WidgetFields.RowHeight;

    protected internal override void ReportWhatItCannotUse(WrittenWidget written)
    {
        if (written.Written.Binding is null)
        {
            written.Report(
                BindingField,
                ContentErrorKind.MissingField,
                "A list reads its rows from a view model's list property, so it is written with a "
                    + $"'{BindingField}' naming one. A list bound to none has no rows to show.");
        }

        written.ReportASizeItCannotUse(
            RowHeightField,
            written.Written.RowHeight,
            1,
            "A list lays every row out at one height, so it is written with how high a row is.");
    }

    protected internal override object StateFrom(
        WidgetDef written, WidgetBinding binding, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(written);
        return new ListWidget(binding.Rows(), (int)written.RowHeight!.Pixels, face, pixelSize);
    }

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

    protected internal override void WriteShownText(WidgetTree tree, int widget, ShownText into) =>
        tree.StateOf<ListWidget>(widget).WriteShownText(into);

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
