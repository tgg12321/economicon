// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// The chart half of a screen's bindings: a line chart's series following a published number, and a bar
/// chart following a published list.
/// </summary>
/// <remarks>
/// A chart follows the same version every other bound widget does, so a frame in which the property did not
/// move records nothing: a history is what the screen really saw published, not one point a frame. The one
/// exception is a series holding no point, whose first publication is recorded whatever it carries, because
/// there is nothing yet for it to have moved against. Unlike a text or a check box, a chart is not filled
/// when it binds - a chart's history is presentation state that starts empty and is only ever filled by the
/// game, through <see cref="ChartSeries.Fill"/>.
/// </remarks>
public sealed partial class BoundValues<TView>
{
    private ChartedSeries[] _charted = [];
    private int _chartedCount;
    private ShownBarChart[] _barCharts = [];
    private int _barChartCount;

    /// <summary>
    /// Has <paramref name="series"/> record the whole-number property called <paramref name="name"/>, one
    /// point for its first publication and one for each after it in which the property moved.
    /// </summary>
    /// <exception cref="ArgumentException">The view model has no whole-number property of that name.</exception>
    public void Charts(ChartSeries series, string name, BoundWhole whole)
    {
        ArgumentNullException.ThrowIfNull(series);
        ArgumentNullException.ThrowIfNull(whole);
        var index = PropertyOf(name, BoundKind.Whole, "a chart series");

        // The conversion to the double a chart plots is bound here, once, so that a frame reads one delegate
        // per series and the series itself never has to know which kind of number it came from.
        Follows(series, index, property => whole(property));
    }

    /// <summary>
    /// Has <paramref name="series"/> record the fixed-point property called <paramref name="name"/>, one
    /// point for its first publication and one for each after it in which the property moved. The point carries the number the value stands for, as
    /// closely as a double can hold it.
    /// </summary>
    /// <exception cref="ArgumentException">The view model has no fixed-point property of that name.</exception>
    public void Charts(ChartSeries series, string name, BoundFixedPoint point)
    {
        ArgumentNullException.ThrowIfNull(series);
        ArgumentNullException.ThrowIfNull(point);
        var index = PropertyOf(name, BoundKind.FixedPoint, "a chart series");
        Follows(series, index, property => (double)point(property));
    }

    /// <summary>
    /// Has <paramref name="chart"/> show column <paramref name="column"/> of the list property called
    /// <paramref name="name"/>, one bar a row in the list's own order, starting with the rows it holds now.
    /// The bars follow the list as it grows and shrinks.
    /// </summary>
    /// <param name="chart">The chart the rows are shown as bars in.</param>
    /// <param name="name">The name of the view model's list property.</param>
    /// <param name="column">Which column of a row holds the value a bar stands for.</param>
    /// <param name="colour">
    /// The colour the bars are drawn in, alpha premultiplied, as a sprite's tint is, or nothing to leave it
    /// to the theme, which draws them in the accent of the chart's own style.
    /// </param>
    /// <param name="rows">The view model's own reader of its list properties.</param>
    /// <exception cref="ArgumentException">
    /// The view model has no list property of that name, or that column holds text, which no bar can stand
    /// for.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The list's rows have no column of that number.</exception>
    public void Charts(BarChartWidget chart, string name, int column, Rgba? colour, BoundRows rows)
    {
        ArgumentNullException.ThrowIfNull(chart);
        ArgumentNullException.ThrowIfNull(rows);
        var source = rows(PropertyOf(name, BoundKind.Rows, "a bar chart"));
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, source.ColumnCount);

        var kind = source.KindOf(column);
        if (kind == ColumnKind.Text)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "View model {0}'s list {1} holds text in column {2}, and a bar stands for a number.",
                    TView.BoundViewName,
                    name,
                    column),
                nameof(column));
        }

        Room(ref _barCharts, _barChartCount);
        _barCharts[_barChartCount] = new ShownBarChart(chart, source, colour, column, kind == ColumnKind.Whole);
        ShowTheRows(ref _barCharts[_barChartCount]);
        _barChartCount++;
    }

    private void Follows(ChartSeries series, int index, ChartedValue read)
    {
        Room(ref _charted, _chartedCount);
        _charted[_chartedCount++] = new ChartedSeries(series, read, index, _view.VersionOf(index));
    }

    /// <summary>
    /// Records a point in every charted series whose property moved, at the tick of the publication the
    /// frame is drawing, and answers how many recorded one.
    /// </summary>
    private int AppendedPoints(long tick)
    {
        // Minus one is the tick before the world has published once, and no tick a point can be put at.
        if (tick < 0)
        {
            return 0;
        }

        var appended = 0;
        for (var charted = 0; charted < _chartedCount; charted++)
        {
            ref var bound = ref _charted[charted];
            var version = _view.VersionOf(bound.Index);

            // A series holding no point has nothing to have moved against, so its first publication is
            // recorded whatever it carries: a game publishing the zero its property started at would
            // otherwise lose that publication and its chart would begin a publication late.
            if (version == bound.Version && bound.Series.PointsHeld > 0)
            {
                continue;
            }

            bound.Version = version;

            // A tick the series already holds records nothing: a frame redrawn over the publication before
            // it leaves the history as the screen really saw it.
            if (bound.Series.AppendIfNewer(tick, bound.Read(bound.Index)))
            {
                appended++;
            }
        }

        return appended;
    }

    /// <summary>
    /// Reads every bound list whose rows were reported changed, or whose length moved, into its chart, and
    /// answers how many charts it wrote into. A list that shrank reports nothing about the rows it dropped,
    /// so the length is compared as well.
    /// </summary>
    private int ShownBarCharts()
    {
        var written = 0;
        for (var shown = 0; shown < _barChartCount; shown++)
        {
            ref var bound = ref _barCharts[shown];
            if (bound.Reports == bound.Rows.Reports && bound.BarCount == bound.Rows.RowCount)
            {
                continue;
            }

            ShowTheRows(ref bound);
            written++;
        }

        return written;
    }

    // The values are read into a buffer of the binding's own because a chart takes them as one span. It only
    // ever grows, so a list that settles at a length stops allocating, as the chart's own buffer does.
    private static void ShowTheRows(ref ShownBarChart bound)
    {
        var rows = bound.Rows;
        var count = rows.RowCount;
        if (bound.Values.Length < count)
        {
            Array.Resize(ref bound.Values, int.Max(count, bound.Values.Length * 2));
        }

        for (var row = 0; row < count; row++)
        {
            bound.Values[row] = bound.WholeColumn
                ? rows.Whole(row, bound.Column)
                : (double)rows.FixedPoint(row, bound.Column);
        }

        bound.Chart.Show(bound.Values.AsSpan(0, count), bound.Colour);
        bound.Reports = rows.Reports;
        bound.BarCount = count;
    }

    /// <summary>The value a charted series records, whatever kind of number the view model holds it as.</summary>
    private delegate double ChartedValue(int index);

    private struct ChartedSeries(ChartSeries series, ChartedValue read, int index, int version)
    {
        internal readonly ChartSeries Series = series;
        internal readonly ChartedValue Read = read;
        internal readonly int Index = index;
        internal int Version = version;
    }

    private struct ShownBarChart(
        BarChartWidget chart, RowSource rows, Rgba? colour, int column, bool wholeColumn)
    {
        internal readonly BarChartWidget Chart = chart;
        internal readonly RowSource Rows = rows;
        internal readonly Rgba? Colour = colour;
        internal readonly int Column = column;
        internal readonly bool WholeColumn = wholeColumn;
        internal double[] Values = [];
        internal int Reports = -1;
        internal int BarCount = -1;
    }
}
