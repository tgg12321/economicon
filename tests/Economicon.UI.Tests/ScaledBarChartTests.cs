// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A bar chart of 200 bars in a chart 300 logical units wide, at the three display scales: every bar is
/// drawn, every one of them covers a physical pixel column of its own, and none of them reaches outside the
/// plot (work/m5-charts/goal.md, "Bars are correct").
/// </summary>
internal sealed class ScaledBarChartTests
{
    private const int PixelSize = 4;
    private const int Bars = 200;

    /// <summary>The narrow chart the goal names: 200 bars in 300 logical units.</summary>
    private const int LogicalWidth = 300;
    private const int LogicalHeight = 200;

    private static readonly Rgba Ink = new(200, 0, 0, 255);

    [TestCase(1, 1)]
    [TestCase(3, 2)]
    [TestCase(2, 1)]
    public void WriteDrawList_TwoHundredBarsInANarrowChart_DrawsEveryOneOfThem(int numerator, int denominator)
    {
        var bars = AFrameAt(UiScale.OfRatio(numerator, denominator), out var chart, out _);

        Assert.Multiple(() =>
        {
            Assert.That(bars, Has.Length.EqualTo(Bars));
            Assert.That(chart.Report.PointsDrawn, Is.EqualTo(Bars));
        });
    }

    [TestCase(1, 1)]
    [TestCase(3, 2)]
    [TestCase(2, 1)]
    public void WriteDrawList_TwoHundredBarsInANarrowChart_GivesEveryBarAPixelColumnOfItsOwn(
        int numerator, int denominator)
    {
        var scale = UiScale.OfRatio(numerator, denominator);

        var bars = AFrameAt(scale, out _, out var plot);

        var inPixels = bars.Select(bar => scale.PixelsOf(bar.Rectangle)).ToArray();
        var plotInPixels = scale.PixelsOf(plot);
        Assert.Multiple(() =>
        {
            Assert.That(
                inPixels.Select(bar => bar.Width),
                Is.All.GreaterThanOrEqualTo(1),
                "no bar vanishes between two pixel columns");
            Assert.That(
                inPixels.Select(bar => bar.Height),
                Is.All.GreaterThanOrEqualTo(1),
                "nor between two pixel rows");
            Assert.That(inPixels.Select(bar => bar.X), Is.Ordered, "the bars run left to right");
            Assert.That(
                inPixels.Select(bar => bar.X),
                Is.All.InRange(plotInPixels.X, plotInPixels.X + plotInPixels.Width - 1),
                "every bar starts inside the plot");
            Assert.That(
                inPixels.Select(bar => bar.X + bar.Width),
                Is.All.LessThanOrEqualTo(plotInPixels.X + plotInPixels.Width),
                "and ends inside it");
        });
    }

    [TestCase(1, 1)]
    [TestCase(3, 2)]
    [TestCase(2, 1)]
    public void WriteDrawList_TwoHundredBarsInANarrowChart_LeavesNoTwoBarsOnTopOfEachOther(
        int numerator, int denominator)
    {
        var scale = UiScale.OfRatio(numerator, denominator);

        var bars = AFrameAt(scale, out _, out _);

        var ends = bars.Select(bar => scale.PixelsOf(bar.Rectangle)).Select(bar => bar.X + bar.Width).ToArray();
        var starts = bars.Select(bar => scale.PixelsOf(bar.Rectangle).X).Skip(1).ToArray();
        Assert.That(
            starts.Zip(ends, (start, end) => start - end),
            Is.All.GreaterThanOrEqualTo(0),
            "each bar starts at or after the end of the one before it");
    }

    /// <summary>
    /// A frame of a chart of 200 bars, all positive and each a different height, laid out at a scale. Answers
    /// the bars' own quads, the chart and the plot in logical units.
    /// </summary>
    private static DrawQuad[] AFrameAt(UiScale scale, out BarChartWidget chart, out LaidOutRect plot)
    {
        chart = new BarChartWidget(new FixedAdvanceFontFace(), PixelSize);
        var values = new double[Bars];
        for (var bar = 0; bar < Bars; bar++)
        {
            values[bar] = ((bar * 37) % 101) + 1;
        }

        chart.Show(values, Ink);

        var tree = new WidgetTree();
        var widget = Trees.WithBarChart(tree, chart);
        var list = new UiDrawList(
            new DrawQuad[512],
            new DrawGlyphRun[64],
            new LaidOutGlyph[4096],
            new DrawPolyline[4],
            new Vector2[64]);
        // The chart stays 300 logical units wide at every scale, so the target it is laid out in grows with
        // the scale: that is the chart the goal names, drawn on a display that scales.
        tree.LayOut(
            LogicalWidth * scale.Numerator / scale.Denominator,
            LogicalHeight * scale.Numerator / scale.Denominator,
            scale);
        list.StartFrame(new LaidOutRect(0, 0, LogicalWidth, LogicalHeight));
        tree.WriteDrawList(list, default);

        plot = chart.PlotIn(tree.RectangleOf(widget));
        return list.Quads.ToArray().Where(quad => quad.Tint == Ink).ToArray();
    }
}
