// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Text.Json;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a chart says about itself, read back from its JSON, so an agent can see how much history a chart
/// holds, how much of it the last frame read and drew, and how many segments it wrote, without a window.
/// </summary>
internal sealed class ChartReportJsonTests
{
    private const int PixelSize = 4;
    private const int Capacity = 64;
    private const int PointsAppended = 12;
    private const int ScreenWidth = 64;
    private const int ScreenHeight = 48;

    private static readonly ChartStyle Style = ChartStyle.Neutral with
    {
        ValueGutter = 16,
        TickGutter = 8,
        LabelGap = 2,
        TargetTicks = 2,
    };

    [Test]
    public void Write_AFrameOfAChartOfTwoSeries_GivesPointsHeldReadDrawnAndSegments()
    {
        var report = AFrameOfTwoSeries();
        using var written = new MemoryStream();

        ChartReportJson.Write(report, written);

        using var read = JsonDocument.Parse(written.ToArray());
        var fields = read.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(fields.GetProperty("pointsHeld").GetInt32(), Is.EqualTo(2 * PointsAppended));
            Assert.That(fields.GetProperty("pointsRead").GetInt32(), Is.EqualTo(report.PointsRead));
            Assert.That(fields.GetProperty("pointsDrawn").GetInt32(), Is.EqualTo(report.PointsDrawn));
            Assert.That(fields.GetProperty("segments").GetInt32(), Is.EqualTo(report.Segments));
            Assert.That(report.Segments, Is.GreaterThan(0), "the frame drew lines");
        });
    }

    private static ChartReport AFrameOfTwoSeries()
    {
        var chart = new LineChartWidget(new FixedAdvanceFontFace(), PixelSize) { Style = Style };
        for (var series = 0; series < 2; series++)
        {
            var points = new ChartSeries(Capacity, ScreenWidth);
            for (var tick = 0L; tick < PointsAppended; tick++)
            {
                points.Append(tick, tick + series);
            }

            chart.Add(points, new Rgba(200, 0, 0, 255));
        }

        var tree = new WidgetTree();
        Trees.WithChart(tree, chart);
        var list = new UiDrawList(
            new DrawQuad[64],
            new DrawGlyphRun[64],
            new LaidOutGlyph[4096],
            new DrawPolyline[4],
            new Vector2[512]);
        tree.LayOut(ScreenWidth, ScreenHeight);
        list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
        tree.WriteDrawList(list, default);
        return chart.Report;
    }
}
