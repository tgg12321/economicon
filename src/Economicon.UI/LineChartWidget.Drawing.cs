// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;

namespace Economicon.UI;

// Writing a frame of a chart: reduce every series, work out both axes from what the reductions kept, then
// write the three layers the draw list keeps apart - the plot and its grid as quads, the series as lines, the
// labels as glyph runs - so each layer reaches the renderer as one batch.
public sealed partial class LineChartWidget
{
    // The range the reductions came to, kept between reducing and drawing rather than passed through every
    // method of the walk below.
    private double _lowestValue;
    private double _highestValue;
    private long _oldestTick;
    private long _newestTick;

    /// <summary>The part of a chart's box the plot itself takes: the box inside the two label gutters.</summary>
    public LaidOutRect PlotIn(LaidOutRect box) => _plot.RectangleIn(box);

    /// <summary>
    /// Writes the chart into a frame of a draw list, in the box the layout gave it and under the clip of the
    /// scroll containers above it. The series are written under that clip cut down to the plot, so no part of
    /// a line reaches the labels or anything outside the chart. Allocates nothing once the plot has its size.
    /// </summary>
    /// <exception cref="ArgumentException">The list has no room for what the chart draws.</exception>
    internal void WriteDrawList(UiDrawList list, UiScale scale, LaidOutRect box, LaidOutRect clip)
    {
        list.ThrowIfNoFrameHasStarted();
        _report = default;

        var plot = PlotIn(box);
        var plotInPixels = scale.PixelsOf(plot);
        if (!ChartPlot.IsBigEnough(plot, plotInPixels))
        {
            return;
        }

        ReduceEverySeries(plotInPixels.Width);
        list.ClipTo(clip);
        if (_report.PointsDrawn == 0)
        {
            ThrowIfTheListHasNoRoom(list, 1, 0);
            list.AddQuad(plot, _plot.PlotBackground);
            return;
        }

        _plot.LayOutAxes(_lowestValue, _highestValue, _oldestTick, _newestTick, plotInPixels, scale);
        var labelled = _plot.LabelsKept;
        ThrowIfTheListHasNoRoom(list, 1 + labelled, labelled);

        list.AddQuad(plot, _plot.PlotBackground);
        _plot.WriteTheGrid(list, scale, plot);
        WriteTheSeries(list, scale, plot, plotInPixels, clip);
        list.ClipTo(clip);
        _plot.WriteTheLabels(list, scale, box, plot, plotInPixels);
    }

    private void WriteTheSeries(
        UiDrawList list, UiScale scale, LaidOutRect plot, LaidOutRect plotInPixels, LaidOutRect clip)
    {
        var inside = plot.IntersectedWith(clip);
        if (inside.Width == 0 || inside.Height == 0)
        {
            // Nothing of the plot is shown, so every segment would be thrown away a pixel at a time.
            return;
        }

        list.ClipTo(inside);
        var values = _plot.Values;
        var ticks = _plot.Across;
        var width = (float)_plot.Style.LineWidth * scale.Numerator / scale.Denominator;
        var segments = 0;
        for (var series = 0; series < _series.Length; series++)
        {
            var drawn = _drawnPerSeries[series];
            if (drawn == 0)
            {
                continue;
            }

            var reduced = _reduced.AsSpan(series * 2 * _columns, drawn);
            for (var point = 0; point < drawn; point++)
            {
                _polyline[point] = new Vector2(
                    plotInPixels.X + ticks.PixelOf(reduced[point].Tick),
                    plotInPixels.Y + values.PixelOf(reduced[point].Value));
            }

            // A series of one point is drawn as a segment with both ends in the same place, which the
            // renderer draws as the round end of a line: one reading still shows.
            if (drawn == 1)
            {
                _polyline[1] = _polyline[0];
                drawn = 2;
            }

            list.AddPolyline(_polyline.AsSpan(0, drawn), width, _colours[series] ?? _plot.Ink);
            segments += drawn - 1;
        }

        _report = _report with { Segments = segments };
    }

    private void ReduceEverySeries(int columns)
    {
        MakeRoomFor(columns);

        var held = 0;
        var read = 0;
        var drawn = 0;
        _lowestValue = double.MaxValue;
        _highestValue = double.MinValue;
        _oldestTick = long.MaxValue;
        _newestTick = long.MinValue;

        for (var series = 0; series < _series.Length; series++)
        {
            var wrote = _series[series].Reduce(_reduced.AsSpan(series * 2 * columns, 2 * columns));
            _drawnPerSeries[series] = wrote;
            var report = _series[series].Report;
            held += report.PointsHeld;
            read += report.PointsRead;
            drawn += wrote;
            TakeTheRangeOf(_reduced.AsSpan(series * 2 * columns, wrote));
        }

        _report = new ChartReport(held, read, drawn, 0);
    }

    // A reduction is written oldest first, so its ends are its range of ticks. Its values are finite, which a
    // series sees to, so they are compared plainly and in locals: over a chart's 80,000 points that is a fifth
    // of what Math.Min and Math.Max into the fields cost (work/m5-charts/progress.md, 2026-12-25).
    private void TakeTheRangeOf(ReadOnlySpan<ChartPoint> reduced)
    {
        if (reduced.IsEmpty)
        {
            return;
        }

        _oldestTick = Math.Min(_oldestTick, reduced[0].Tick);
        _newestTick = Math.Max(_newestTick, reduced[^1].Tick);

        var lowest = _lowestValue;
        var highest = _highestValue;
        foreach (ref readonly var point in reduced)
        {
            var value = point.Value;
            lowest = value < lowest ? value : lowest;
            highest = value > highest ? value : highest;
        }

        _lowestValue = lowest;
        _highestValue = highest;
    }

    // Reducing to another width reads every point of every series and may grow the buffers, so it belongs to
    // a chart that has just been laid out at a new size and not to a steady frame, which finds everything
    // already the size it needs.
    private void MakeRoomFor(int columns)
    {
        var points = 2 * columns * _series.Length;
        _columns = columns;

        // Every series, not only when the width changed: one added since the last frame was built for a plot
        // of its own and would otherwise reduce to that width in this chart's buffer. Resizing a series
        // already this wide costs a comparison.
        foreach (var series in _series)
        {
            series.Resize(columns);
        }

        if (_reduced.Length < points)
        {
            Array.Resize(ref _reduced, points);
        }

        if (_polyline.Length < 2 * columns)
        {
            Array.Resize(ref _polyline, 2 * columns);
        }
    }

    private void ThrowIfTheListHasNoRoom(UiDrawList list, int quads, int runs)
    {
        var points = 0;
        var lines = 0;
        for (var series = 0; series < _series.Length; series++)
        {
            if (_drawnPerSeries[series] > 0)
            {
                lines++;
                points += Math.Max(2, _drawnPerSeries[series]);
            }
        }

        var glyphs = runs * ChartAxis.LongestLabel;
        if (list.RoomForQuads >= quads
            && list.RoomForGlyphRuns >= runs
            && list.RoomForGlyphs >= glyphs
            && list.RoomForPolylines >= lines
            && list.RoomForLinePoints >= points)
        {
            return;
        }

        throw new ArgumentException(
            string.Format(
                CultureInfo.InvariantCulture,
                "The draw list has room for {0} more quads, {1} more glyph runs, {2} more glyphs, {3} more "
                    + "lines and {4} more line points, and this chart needs {5}, {6}, {7}, {8} and {9}.",
                list.RoomForQuads,
                list.RoomForGlyphRuns,
                list.RoomForGlyphs,
                list.RoomForPolylines,
                list.RoomForLinePoints,
                quads,
                runs,
                glyphs,
                lines,
                points),
            nameof(list));
    }
}
