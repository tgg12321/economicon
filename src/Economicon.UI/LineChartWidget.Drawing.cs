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
    public LaidOutRect PlotIn(LaidOutRect box) =>
        new(
            box.X + _style.ValueGutter,
            box.Y,
            Math.Max(0, box.Width - _style.ValueGutter),
            Math.Max(0, box.Height - _style.TickGutter));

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
        if (plot.Width < SmallestPlot
            || plot.Height < SmallestPlot
            || plotInPixels.Width < SmallestPlot
            || plotInPixels.Height < SmallestPlot)
        {
            return;
        }

        ReduceEverySeries(plotInPixels.Width);
        list.ClipTo(clip);
        if (_report.PointsDrawn == 0)
        {
            ThrowIfTheListHasNoRoom(list, 1, 0);
            list.AddQuad(plot, _style.PlotBackground);
            return;
        }

        var values = ChartAxis.Of(
            _lowestValue, _highestValue, plotInPixels.Height, AxisDirection.Up, _style.TargetTicks);
        var ticks = ChartAxis.Of(
            _oldestTick, _newestTick, plotInPixels.Width, AxisDirection.Across, _style.TargetTicks);
        var labelGap = scale.PixelsOf(_style.LabelGap);
        var valueLabels = values.LayOutLabels(_valueTicks, _valueLabelText, _face, _pixelSize, labelGap);
        var tickLabels = ticks.LayOutLabels(_tickTicks, _tickLabelText, _face, _pixelSize, labelGap);
        var labelled = valueLabels.Kept + tickLabels.Kept;
        ThrowIfTheListHasNoRoom(list, 1 + labelled, labelled);

        list.AddQuad(plot, _style.PlotBackground);
        WriteTheGrid(list, scale, plot, valueLabels.Kept, tickLabels.Kept);
        WriteTheSeries(list, scale, plot, plotInPixels, clip, values, ticks);
        list.ClipTo(clip);
        WriteTheLabels(list, scale, box, plot, plotInPixels, valueLabels.Kept, tickLabels.Kept, labelGap);
    }

    // Each axis's own line is the grid line at its lowest tick, which is on the plot's edge and is always
    // labelled: the thinning keeps the lowest tick and drops from there.
    private void WriteTheGrid(UiDrawList list, UiScale scale, LaidOutRect plot, int values, int ticks)
    {
        for (var tick = 0; tick < values; tick++)
        {
            var down = LogicalOfPixels(_valueTicks[tick].Pixel, scale);
            list.AddQuad(new LaidOutRect(plot.X, plot.Y + down, plot.Width, _style.GridWidth), _style.Grid);
        }

        for (var tick = 0; tick < ticks; tick++)
        {
            var along = LogicalOfPixels(_tickTicks[tick].Pixel, scale);
            list.AddQuad(new LaidOutRect(plot.X + along, plot.Y, _style.GridWidth, plot.Height), _style.Grid);
        }
    }

    private void WriteTheSeries(
        UiDrawList list,
        UiScale scale,
        LaidOutRect plot,
        LaidOutRect plotInPixels,
        LaidOutRect clip,
        ChartAxis values,
        ChartAxis ticks)
    {
        var inside = plot.IntersectedWith(clip);
        if (inside.Width == 0 || inside.Height == 0)
        {
            // Nothing of the plot is shown, so every segment would be thrown away a pixel at a time.
            return;
        }

        list.ClipTo(inside);
        var width = (float)_style.LineWidth * scale.Numerator / scale.Denominator;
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

            list.AddPolyline(_polyline.AsSpan(0, drawn), width, _colours[series]);
            segments += drawn - 1;
        }

        _report = _report with { Segments = segments };
    }

    private void WriteTheLabels(
        UiDrawList list,
        UiScale scale,
        LaidOutRect box,
        LaidOutRect plot,
        LaidOutRect plotInPixels,
        int values,
        int ticks,
        int labelGap)
    {
        var metrics = _face.Metrics(_pixelSize);
        var line = LogicalOfPixels(metrics.Ascent + metrics.Descent, scale);
        var gutterInPixels = scale.PixelsOf(box.X + _style.ValueGutter) - scale.PixelsOf(box.X);

        for (var tick = 0; tick < values; tick++)
        {
            // Right against the plot and centred on the tick, so the label reads as the value of the grid
            // line beside it.
            var laid = LayOutLabel(_valueTicks[tick], _valueLabelText);
            var area = new LaidOutRect(
                box.X,
                plot.Y + LogicalOfPixels(_valueTicks[tick].Pixel, scale) - (line / 2),
                _style.ValueGutter,
                line);
            // A label wider than the gutter starts at the gutter's own left edge, so that a chart whose
            // style leaves too little room draws over its plot rather than over whatever is left of it.
            ShiftTheGlyphs(laid.Count, Math.Max(0, gutterInPixels - labelGap - laid.Width));
            list.AddGlyphRun(area, _pixelSize, _style.Labels, _glyphs.AsSpan(0, laid.Count));
        }

        for (var tick = 0; tick < ticks; tick++)
        {
            // Centred under its grid line, and never past either end of the plot, so the first and last
            // labels stay inside the chart's own box.
            var laid = LayOutLabel(_tickTicks[tick], _tickLabelText);
            var area = new LaidOutRect(plot.X, plot.Y + plot.Height, plot.Width, _style.TickGutter);
            var centred = _tickTicks[tick].Pixel - (laid.Width / 2);
            ShiftTheGlyphs(laid.Count, Math.Clamp(centred, 0, Math.Max(0, plotInPixels.Width - laid.Width)));
            list.AddGlyphRun(area, _pixelSize, _style.Labels, _glyphs.AsSpan(0, laid.Count));
        }
    }

    private (int Count, int Width) LayOutLabel(AxisTick tick, char[] text)
    {
        var laid = TextLayout.Of(
            text.AsSpan(tick.LabelStart, tick.LabelLength),
            _face,
            _pixelSize,
            int.MaxValue / 2,
            _glyphs);
        return (laid.GlyphCount, laid.Width);
    }

    private void ShiftTheGlyphs(int count, int by)
    {
        for (var glyph = 0; glyph < count; glyph++)
        {
            _glyphs[glyph] = _glyphs[glyph] with { X = _glyphs[glyph].X + by };
        }
    }

    // A pixel of the plot back in the logical units the grid and the labels are placed in. Exact where the
    // display scales nothing; where it does not, a grid line can land a pixel from the data it marks, which
    // is why the labels are placed from the same number as the grid rather than from the pixel.
    private static int LogicalOfPixels(int pixels, UiScale scale) =>
        ((pixels * scale.Denominator) + (scale.Numerator / 2)) / scale.Numerator;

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

    private void TakeTheRangeOf(ReadOnlySpan<ChartPoint> reduced)
    {
        foreach (var point in reduced)
        {
            _lowestValue = Math.Min(_lowestValue, point.Value);
            _highestValue = Math.Max(_highestValue, point.Value);
            _oldestTick = Math.Min(_oldestTick, point.Tick);
            _newestTick = Math.Max(_newestTick, point.Tick);
        }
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
