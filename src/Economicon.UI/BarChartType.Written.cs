// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.UI;

/// <summary>
/// The half of the bar chart kind that reads what a layout file wrote for one of its widgets: the list its
/// bars stand for, which column of that list's rows holds a bar's value, the colour they are drawn in, and
/// the faults a file that wrote none of those leaves behind. Nothing here runs on a frame.
/// </summary>
internal sealed partial class BarChartType
{
    // The fields a fault points at, as a layout file writes them.
    internal const string ColumnField = "column";

    private const string BindingField = "binding";

    private const string ColourField = "colour";

    protected internal override BoundKind? ShowsBoundValue => BoundKind.Rows;

    protected internal override int? ColumnReadOfTheRows(WidgetDef written)
    {
        ArgumentNullException.ThrowIfNull(written);
        return written.Column is { } column && column.Index is >= 0 and <= int.MaxValue
            ? (int)column.Index
            : null;
    }

    protected internal override WidgetFields FieldsItReads => WidgetFields.Column | WidgetFields.Colour;

    protected internal override void ReportWhatItCannotUse(WrittenWidget written)
    {
        var chart = written.Written;
        if (chart.Binding is null)
        {
            written.Report(
                BindingField,
                ContentErrorKind.MissingField,
                "A bar chart stands one bar for each row of a view model's list property, so it is written "
                    + $"with a '{BindingField}' naming one. A chart bound to none has nothing to stand for.");
        }

        ReportAColumnItCannotRead(written, chart.Column);
        if (chart.Colour is { } colour && ThemeLibrary.ColourOf(colour) is null)
        {
            written.Report(
                ColourField,
                ContentErrorKind.WrongFieldType,
                $"'{colour}' is no colour. A colour is written as '#rrggbb', or as '#rrggbbaa' when it is "
                    + "not opaque, in hexadecimal digits. Leave it out to draw the bars in the colour the "
                    + "theme gives the chart.");
        }
    }

    protected internal override object StateFrom(
        WidgetDef written, WidgetBinding binding, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(written);
        var chart = new BarChartWidget(face, pixelSize);
        binding.Charts(
            chart,
            (int)written.Column!.Index,
            written.Colour is null ? null : ThemeLibrary.ColourOf(written.Colour));
        return chart;
    }

    // Only that the column is a column at all: whether the rows the chart is bound to have one of that
    // number is checked where the binding is, which is the only place the view model's own rows are known
    // (ScreenLibrary.Bindings.cs).
    private static void ReportAColumnItCannotRead(WrittenWidget written, ColumnIndexDef? column)
    {
        if (column is null)
        {
            written.Report(
                ColumnField,
                ContentErrorKind.MissingField,
                "A bar stands for one column of the rows the chart is bound to, so it is written with which "
                    + $"column that is. This widget is written with no '{ColumnField}'.");
            return;
        }

        if (column.Index is >= 0 and <= int.MaxValue)
        {
            return;
        }

        written.Report(
            ColumnField,
            ContentErrorKind.FieldOutOfRange,
            $"A column is counted from zero, and this '{ColumnField}' is written as {column.Index}.");
    }
}
