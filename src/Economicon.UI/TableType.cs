// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The <c>engine:table</c> kind: the rows of one <see cref="TableWidget"/>, laid out and drawn by it in the
/// colours and sizes of the style of its kind and class, with the header strip styled by the
/// <see cref="TableWidget.HeaderStyleClass"/> class over that style.
/// </summary>
internal sealed class TableType() : WidgetType(WidgetTree.Table)
{
    // The fields a fault about the columns points at, as a layout file writes them.
    private const string ColumnsField = "columns";

    private const string RowHeightField = "rowHeight";

    private const string BindingField = "binding";

    private const string PlacesField = "places";

    private const string ShownField = "shown";

    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip)
    {
        var table = tree.StateOf<TableWidget>(widget);
        ref readonly var style = ref tree.StyleOf(widget);
        table.DrawAt(style.Height, style.FontSize, tree.Face);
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

    protected internal override BoundKind? ShowsBoundValue => BoundKind.Rows;

    protected internal override int? ColumnsShown(WidgetDef written)
    {
        ArgumentNullException.ThrowIfNull(written);
        return written.Columns?.Count ?? 0;
    }

    protected internal override WidgetFields FieldsItReads =>
        WidgetFields.Columns | WidgetFields.RowHeight;

    protected internal override void ReportWhatItCannotUse(WrittenWidget written)
    {
        var table = written.Written;
        if (table.Binding is null)
        {
            written.Report(
                BindingField,
                ContentErrorKind.MissingField,
                "A table reads its rows from a view model's list property, so it is written with a "
                    + $"'{BindingField}' naming one. A table bound to none has no rows and no columns to "
                    + "show them in.");
        }

        if (table.Columns is not { Count: > 0 })
        {
            written.Report(
                ColumnsField,
                ContentErrorKind.MissingField,
                "A table shows its rows in columns, so it is written with one column per column of the rows "
                    + "it is bound to, each with its name and its width.");
        }

        written.ReportASizeItCannotUse(
            RowHeightField,
            table.RowHeight,
            1,
            "A table lays every row out at one height, so it is written with how high a row is.");
        ReportTheColumnsItCannotUse(written, table.Columns);
    }

    protected internal override object StateFrom(
        WidgetDef written, WidgetBinding binding, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(written);
        var columns = written.Columns!;
        var widths = new int[columns.Count];
        var headers = new string[columns.Count];
        var places = new int[columns.Count];
        for (var column = 0; column < columns.Count; column++)
        {
            widths[column] = (int)columns[column].Width;
            headers[column] = columns[column].Header;
            places[column] = (int?)columns[column].Places?.Shown ?? Fixed64.EveryPlace;
        }

        return new TableWidget(
            binding.Rows(), widths, (int)written.RowHeight!.Pixels, face, pixelSize, headers, places);
    }

    // A click on a header sorts the table by that column, so the table answers the pointer rather than
    // letting the click fall through to the container behind it, wherever on the table it lands.
    /// <summary>
    /// Reports the row the table has picked, as a row of its source and not a place on the screen, how many
    /// rows that source holds, where the rows are scrolled to, the column and direction it is sorted by, and
    /// where on screen the topmost row it shows is drawn, so a pointer can be aimed at a row by its pixels
    /// (<see cref="TableWidget.TheTopmostRowShown"/>).
    /// </summary>
    protected internal override void WriteState(WidgetTree tree, int widget, ReportedState state)
    {
        var table = tree.StateOf<TableWidget>(widget);
        state.Write("selectedRow", table.SelectedRow);
        state.Write("rowCount", table.Rows.RowCount);
        state.Write("scrollOffset", table.ScrollOffset);
        state.Write("sortedColumn", table.SortedColumn);
        state.Write("sortedDirection", table.SortedDirection == SortDirection.Ascending ? "ascending" : "descending");
        var (firstRow, box) = table.TheTopmostRowShown(tree);
        state.Write("firstRowShown", firstRow);
        state.Write("firstRowXInPixels", box.X);
        state.Write("firstRowYInPixels", box.Y);
        state.Write("rowWidthInPixels", box.Width);
        state.Write("rowHeightInPixels", box.Height);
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

    // Each column on its own, so a file with two of them wrong hears about both in one run.
    private static void ReportTheColumnsItCannotUse(
        WrittenWidget written, IReadOnlyList<ColumnDef>? columns)
    {
        if (columns is null)
        {
            return;
        }

        for (var column = 0; column < columns.Count; column++)
        {
            written.ReportASizeItCannotUse(
                $"{ColumnsField}[{column}].width",
                new PixelsDef { Pixels = columns[column].Width },
                0,
                $"A table's column is this wide, and this one is column {column} of it.");
            ReportThePlacesItCannotShow(written, column, columns[column].Places);
        }
    }

    // A fixed-point value has ten decimal places and no more, so a column asking for an eleventh asks for a
    // digit no value has: the file is wrong and the load says so rather than the table showing a zero.
    private static void ReportThePlacesItCannotShow(WrittenWidget written, int column, PlacesDef? places)
    {
        if (places is null || places.Shown is >= 0 and <= Fixed64.MostPlaces)
        {
            return;
        }

        written.Report(
            $"{ColumnsField}[{column}].{PlacesField}.{ShownField}",
            ContentErrorKind.FieldOutOfRange,
            string.Format(
                CultureInfo.InvariantCulture,
                "A table's column shows its fixed-point values to 0 to {0} decimal places, or to every place "
                    + "it has where the column writes none, and column {1} of this one writes {2}.",
                Fixed64.MostPlaces,
                column,
                places.Shown));
    }

    protected internal override void WriteShownText(WidgetTree tree, int widget, ShownText into) =>
        tree.StateOf<TableWidget>(widget).WriteShownText(into, theStyleSizesIt: true);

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
            style.Accent ?? NeutralLook.SelectedRow,
            style.SelectedForeground ?? style.Foreground ?? NeutralLook.SelectedRowText);
    }
}
