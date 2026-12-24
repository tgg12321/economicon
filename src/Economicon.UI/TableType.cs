// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The <c>engine:table</c> kind: the rows of one <see cref="TableWidget"/>, laid out and drawn by it in the
/// colours and sizes of the style of its kind and class, with the header strip styled by the
/// <see cref="TableWidget.HeaderStyleClass"/> class over that style.
/// </summary>
internal sealed class TableType() : WidgetType(WidgetTree.Table)
{
    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip)
    {
        var table = tree.StateOf<TableWidget>(widget);
        ref readonly var style = ref tree.StyleOf(widget);
        table.DrawAt(style.Height, style.FontSize);
        table.LayOut(tree.RectangleOf(widget), clip);
        return table.CellTextsRebuilt;
    }

    protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
    {
        var table = tree.StateOf<TableWidget>(widget);
        table.WriteDrawList(list, TintsOf(tree, widget, table));
    }

    protected internal override void Restyled(WidgetTree tree, int widget) =>
        tree.StateOf<TableWidget>(widget).HeaderIsStyledBy(
            tree.StyleNumberOf(widget, TableWidget.HeaderStyleClass));

    // A click on a header sorts the table by that column, so the table answers the pointer rather than
    // letting the click fall through to the container behind it, wherever on the table it lands.
    /// <summary>
    /// Reports the row the table has picked, as a row of its source and not a place on the screen, how many
    /// rows that source holds, where the rows are scrolled to, and the column and direction it is sorted by.
    /// </summary>
    protected internal override void WriteState(WidgetTree tree, int widget, ReportedState state)
    {
        var table = tree.StateOf<TableWidget>(widget);
        state.Write("selectedRow", table.SelectedRow);
        state.Write("rowCount", table.Rows.RowCount);
        state.Write("scrollOffset", table.ScrollOffset);
        state.Write("sortedColumn", table.SortedColumn);
        state.Write("sortedDirection", table.SortedDirection == SortDirection.Ascending ? "ascending" : "descending");
    }

    protected internal override bool TakesPointer(WidgetTree tree, int widget) => true;

    // One stop, as a list is: the arrow keys move through the rows and the headers inside it.
    protected internal override bool TakesFocus(WidgetTree tree, int widget) => true;

    protected internal override void Clicked(WidgetTree tree, int widget, PointerFrame frame) =>
        tree.StateOf<TableWidget>(widget).ClickedAt(tree, frame.XInPixels, frame.YInPixels);

    protected internal override bool Navigate(WidgetTree tree, int widget, NavigationAction action) =>
        tree.StateOf<TableWidget>(widget).Navigate(action);

    protected internal override bool TakeTheWheel(
        WidgetTree tree, int widget, int notches, int stepInLogicalUnits) =>
        tree.StateOf<TableWidget>(widget).TakeTheWheel(notches, stepInLogicalUnits);

    protected internal override bool Scrolls(WidgetTree tree, int widget) => true;

    protected internal override WidgetRows RowsOf(WidgetTree tree, int widget) =>
        tree.StateOf<TableWidget>(widget).TheRowsItShows();

    protected internal override int SortableColumns(WidgetTree tree, int widget) =>
        tree.StateOf<TableWidget>(widget).HeaderCount;

    protected internal override LaidOutRect HeaderOfColumn(WidgetTree tree, int widget, int column) =>
        tree.StateOf<TableWidget>(widget).HeaderOf(column);

    protected internal override bool StartLayout(WidgetTree tree, int widget)
    {
        var table = tree.StateOf<TableWidget>(widget);
        table.StartLayout();
        return table.MustLayOutAgain();
    }

    protected internal override void MakeStale(WidgetTree tree, int widget) =>
        tree.StateOf<TableWidget>(widget).MakeEverythingStale();

    // The table's own style holds the rows, the cells and the text; the header class over it holds the
    // strip, whose sorted column takes that class's accent as a picked row takes the table's.
    private static TableTints TintsOf(WidgetTree tree, int widget, TableWidget table)
    {
        ref readonly var style = ref tree.StyleOf(widget);
        ref readonly var header = ref tree.Theme.Style(table.HeaderStyle);
        return new TableTints(
            style.Background ?? NeutralLook.RowBackground,
            style.Surface ?? NeutralLook.Surface,
            style.Foreground ?? NeutralLook.Text,
            header.Surface ?? NeutralLook.Header,
            header.Accent ?? NeutralLook.SortedHeader,
            style.Accent ?? NeutralLook.SelectedRow);
    }
}
