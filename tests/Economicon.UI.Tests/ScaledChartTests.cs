// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A chart on a scaled display: it reduces to the pixel columns the plot really has rather than to its
/// logical width, draws every point inside those pixels, and scales its line width with everything else, so
/// the two-points-a-column limit and the look of the chart hold at a fractional scale too.
/// </summary>
internal sealed class ScaledChartTests
{
    private const int PixelSize = 4;
    private const int Capacity = 512;
    private const int ScreenWidth = 200;
    private const int ScreenHeight = 120;

    private static readonly ChartStyle Style = ChartStyle.Neutral with
    {
        ValueGutter = 24,
        TickGutter = 10,
        LabelGap = 2,
        LineWidth = 2,
        TargetTicks = 3,
    };

    [TestCase(1, 1)]
    [TestCase(3, 2)]
    [TestCase(2, 1)]
    public void LayOut_AChartAtADisplayScale_ReducesToThePlotsOwnPixelColumns(int numerator, int denominator)
    {
        var drawn = AFrameAt(UiScale.OfRatio(numerator, denominator), out var chart, out var list, out var plot);

        Assert.Multiple(() =>
        {
            Assert.That(chart.SeriesAt(0).PlotColumns, Is.EqualTo(plot.Width));
            Assert.That(drawn, Is.GreaterThan(0));
            Assert.That(drawn, Is.LessThanOrEqualTo(2 * plot.Width), "at most two points a pixel column");
            Assert.That(list.Polylines[0].Width, Is.EqualTo(Style.LineWidth * (float)numerator / denominator));
        });
    }

    [TestCase(1, 1)]
    [TestCase(3, 2)]
    [TestCase(2, 1)]
    public void WriteDrawList_AChartAtADisplayScale_PutsEveryPointInThePlotsPixels(
        int numerator, int denominator)
    {
        AFrameAt(UiScale.OfRatio(numerator, denominator), out _, out var list, out var plot);

        var line = list.Polylines[0];
        var points = list.LinePoints.Slice(line.FirstPoint, line.PointCount).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(
                points.Select(point => (int)point.X), Is.All.InRange(plot.X, plot.X + plot.Width - 1));
            Assert.That(
                points.Select(point => (int)point.Y), Is.All.InRange(plot.Y, plot.Y + plot.Height - 1));
        });
    }

    private static int AFrameAt(
        UiScale scale, out LineChartWidget chart, out UiDrawList list, out LaidOutRect plotInPixels)
    {
        chart = new LineChartWidget(new FixedAdvanceFontFace(), PixelSize) { Style = Style };
        var series = new ChartSeries(Capacity, 2);
        for (var tick = 0L; tick < Capacity; tick++)
        {
            series.Append(tick, (tick * 37) % 101);
        }

        chart.Add(series, new Rgba(200, 0, 0, 255));

        var tree = new WidgetTree();
        var widget = Trees.WithChart(tree, chart);
        list = new UiDrawList(
            new DrawQuad[64],
            new DrawGlyphRun[64],
            new LaidOutGlyph[4096],
            new DrawPolyline[4],
            new Vector2[4096]);
        tree.LayOut(ScreenWidth, ScreenHeight, scale);
        list.StartFrame(new LaidOutRect(0, 0, scale.LogicalOf(ScreenWidth), scale.LogicalOf(ScreenHeight)));
        tree.WriteDrawList(list, default);

        plotInPixels = tree.PixelsOf(chart.PlotIn(tree.RectangleOf(widget)));
        return chart.Report.PointsDrawn;
    }
}
