// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

/// <summary>
/// The <c>engine:line-chart</c> kind: one <see cref="LineChartWidget"/>, which works its plot, its axes and
/// its series out from the box the layout gave it as it is written into the draw list.
/// </summary>
internal sealed partial class LineChartType() : WidgetType(WidgetTree.LineChart)
{
    // A chart is a leaf that takes the box its container gives it: there is nothing of it to lay out, and no
    // glyph run is laid out again until it draws.
    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip) => 0;

    protected internal override void WriteShownText(WidgetTree tree, int widget, ShownText into) =>
        tree.StateOf<LineChartWidget>(widget).WriteShownText(into);

    protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
    {
        ArgumentNullException.ThrowIfNull(tree);

        // A chart clips its own layers: its series are cut to the plot and everything else to the clip the
        // containers above it give it. The style is read every frame rather than at a restyle, so a theme
        // that changed reaches the chart in the same frame it reaches every other widget.
        var chart = tree.StateOf<LineChartWidget>(widget);
        chart.ThemedBy(tree.StyleOf(widget), tree.Face);
        chart.WriteDrawList(
            list, tree.ScaleOfTheLastLayout, tree.RectangleOf(widget), tree.ClipOf(widget));
    }

    // A chart answers the pointer only to fill its note with the reading under it: one that was given no
    // note, or has drawn nothing yet, leaves the pointer to whatever is behind it.
    /// <summary>
    /// Reports how many series the chart holds and how many points they hold between them, which is what
    /// says whether a chart an agent reads is empty because nothing was published or because nothing is
    /// drawn, and the ends of the value axis the last frame labelled, so the readings can be read without the
    /// picture.
    /// </summary>
    protected internal override void WriteState(WidgetTree tree, int widget, ReportedState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var chart = tree.StateOf<LineChartWidget>(widget);
        state.Write("series", chart.SeriesCount);
        state.Write("points", PointsHeldBy(chart));
        Span<char> written = stackalloc char[ChartAxis.LongestLabel];
        state.Write("lowest", Digits(chart.Values.Lowest, written));
        state.Write("highest", Digits(chart.Values.Highest, written));
        state.Write("labels", chart.LabelsDrawn);
    }

    protected internal override bool TakesPointer(WidgetTree tree, int widget)
    {
        ArgumentNullException.ThrowIfNull(tree);
        return tree.StateOf<LineChartWidget>(widget).AnswersThePointer;
    }

    protected internal override void Noted(WidgetTree tree, int widget, TooltipWidget note)
    {
        ArgumentNullException.ThrowIfNull(tree);
        tree.StateOf<LineChartWidget>(widget).Note = note;
    }

    protected internal override void Hovered(WidgetTree tree, int widget, PointerFrame frame)
    {
        ArgumentNullException.ThrowIfNull(tree);
        tree.StateOf<LineChartWidget>(widget).NoteTheReadingUnder(
            frame.XInPixels, tree.ScaleOfTheLastLayout, tree.RectangleOf(widget));
    }

    // The note belongs to the chart's widget, and it is told so at every layout rather than by whoever built
    // the screen: a screen rebuilt hands the chart another widget, and a note of the wrong one never opens.
    protected internal override bool StartLayout(WidgetTree tree, int widget)
    {
        ArgumentNullException.ThrowIfNull(tree);
        var chart = tree.StateOf<LineChartWidget>(widget);
        if (chart.Note is not null)
        {
            chart.Note.Owner = tree.HandleOf(widget);
        }

        return false;
    }

    // An axis end as a reader of the screen sees it on the plot: the same digits, culture-invariant, as the
    // labels the chart draws beside it (ChartAxis.Labels), because a state a widget reports is read next to
    // the picture of it.
    private static ReadOnlySpan<char> Digits(double value, Span<char> into) =>
        value.TryFormat(into, out var written, default, CultureInfo.InvariantCulture)
            ? into[..written]
            : throw new ArgumentException(
                $"An axis end of {value} is longer than the {into.Length} characters a label is given.",
                nameof(into));

    // Added up over the series rather than kept by the chart: a chart holds a handful of series, and a count
    // kept beside them would be another thing a series' own Fill and Append had to keep right.
    private static long PointsHeldBy(LineChartWidget chart)
    {
        var points = 0L;
        for (var series = 0; series < chart.SeriesCount; series++)
        {
            points += chart.SeriesAt(series).PointsHeld;
        }

        return points;
    }
}
