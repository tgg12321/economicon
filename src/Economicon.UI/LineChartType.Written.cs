// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;

namespace Economicon.UI;

/// <summary>
/// The half of the line chart kind that reads what a layout file wrote for one of its widgets: the series it
/// draws, how long a history each of them keeps, the colours they are drawn in, and the faults a file that
/// wrote none of those leaves behind. Nothing here runs on a frame.
/// </summary>
internal sealed partial class LineChartType
{
    // The fields a fault points at, as a layout file writes them.
    internal const string SeriesField = "series";

    internal const string PointsHeldField = "pointsHeld";

    // How long a history may be. A chart holds the newest readings in a ring of this many, and a ring larger
    // than the longest run anyone would watch is a mod asking for memory rather than for a chart.
    private const long LongestHistory = 1 << 20;

    // The plot a series reduces to until the chart has been laid out once: the chart narrows every series to
    // its own plot as it draws (LineChartWidget.Drawing.cs), so what a series starts at is never drawn with.
    private const int ColumnsUntilTheFirstLayout = 1;

    protected internal override WidgetFields FieldsItReads =>
        WidgetFields.Series | WidgetFields.PointsHeld;

    protected internal override void ReportWhatItCannotUse(WrittenWidget written)
    {
        var chart = written.Written;
        if (chart.Series is not { Count: > 0 })
        {
            written.Report(
                SeriesField,
                ContentErrorKind.MissingField,
                "A line chart draws a series for each view model property it records, so it is written with "
                    + $"at least one '{SeriesField}'. A chart of none has nothing to draw.");
        }

        ReportAHistoryItCannotKeep(written, chart.PointsHeld);
        ReportTheColoursItCannotRead(written, chart.Series);
    }

    protected internal override object StateFrom(
        WidgetDef written, WidgetBinding binding, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(written);
        var chart = new LineChartWidget(face, pixelSize);
        var held = (int)written.PointsHeld!.Points;
        foreach (var series in written.Series!)
        {
            var history = new ChartSeries(held, ColumnsUntilTheFirstLayout);
            chart.Add(history, series.Colour is null ? null : ThemeLibrary.ColourOf(series.Colour));
            if (series.Binding is { } follows)
            {
                binding.Charts(history, follows);
            }
        }

        return chart;
    }

    private static void ReportAHistoryItCannotKeep(WrittenWidget written, PointsDef? held)
    {
        if (held is null)
        {
            written.Report(
                PointsHeldField,
                ContentErrorKind.MissingField,
                "A line chart keeps the newest readings of each of its series and draws them, so it is "
                    + $"written with how many it keeps. This widget is written with no '{PointsHeldField}'.");
            return;
        }

        if (held.Points is >= 1 and <= LongestHistory)
        {
            return;
        }

        written.Report(
            PointsHeldField,
            ContentErrorKind.FieldOutOfRange,
            string.Format(
                CultureInfo.InvariantCulture,
                "A line chart keeps from 1 to {0} readings of each of its series, and this one is written to "
                    + "keep {1}.",
                LongestHistory,
                held.Points));
    }

    // Each series on its own, so a file with two colours wrong hears about both of them in one run.
    private static void ReportTheColoursItCannotRead(
        WrittenWidget written, IReadOnlyList<SeriesDef>? series)
    {
        if (series is null)
        {
            return;
        }

        for (var at = 0; at < series.Count; at++)
        {
            if (series[at].Colour is not { } colour || ThemeLibrary.ColourOf(colour) is not null)
            {
                continue;
            }

            written.Report(
                $"{SeriesField}[{at}].colour",
                ContentErrorKind.WrongFieldType,
                $"'{colour}' is no colour. A colour is written as '#rrggbb', or as '#rrggbbaa' when it is "
                    + "not opaque, in hexadecimal digits. Leave it out to draw the series in the colour the "
                    + "theme gives the chart.");
        }
    }
}
