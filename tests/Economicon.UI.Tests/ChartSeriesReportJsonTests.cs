// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a series says about itself, read back from its JSON, so an agent can see how much history a chart
/// holds and how much of it the last frame had to read and draw, without a window.
/// </summary>
internal sealed class ChartSeriesReportJsonTests
{
    private const int Capacity = 256;
    private const int Columns = 8;

    [Test]
    public void Report_AFrameThatAppendedOnePointToAFullRing_CountsWhatIsHeldReadAndDrawn()
    {
        var series = new ChartSeries(Capacity, Columns);
        for (var tick = 0L; tick < Capacity; tick++)
        {
            series.Append(tick, (tick * 37) % 101);
        }

        series.Reduce(new ChartPoint[2 * Columns]);

        series.Append(Capacity, 7);
        var drawn = series.Reduce(new ChartPoint[2 * Columns]);
        var report = series.Report;

        Assert.Multiple(() =>
        {
            Assert.That(report.PointsHeld, Is.EqualTo(Capacity));
            Assert.That(report.PointsDrawn, Is.EqualTo(drawn));
            Assert.That(
                report.PointsRead,
                Is.LessThanOrEqualTo(2),
                "a frame that only appended a point must not have read the whole ring");
        });
    }

    [Test]
    public void Report_AFrameThatRebuiltTheReduction_CountsEveryPointItRead()
    {
        var series = new ChartSeries(Capacity, Columns);
        for (var tick = 0L; tick < Capacity; tick++)
        {
            series.Append(tick, 1);
        }

        series.Reduce(new ChartPoint[2 * Columns]);
        series.Resize(Columns * 4);
        series.Reduce(new ChartPoint[8 * Columns]);

        Assert.That(series.Report.PointsRead, Is.EqualTo(Capacity), "a resize reads the ring once");
    }

    [Test]
    public void Write_ASeriesReport_IsOneObjectHoldingThePointsHeldReadAndDrawn()
    {
        var series = new ChartSeries(Capacity, Columns);
        series.Append(1, 2);
        series.Append(2, 3);
        var drawn = series.Reduce(new ChartPoint[2 * Columns]);
        using var output = new MemoryStream();

        ChartSeriesReportJson.Write(series.Report, output);

        using var read = JsonDocument.Parse(output.ToArray());
        var root = read.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(root.GetProperty("pointsHeld").GetInt32(), Is.EqualTo(2));
            Assert.That(root.GetProperty("pointsRead").GetInt32(), Is.EqualTo(series.Report.PointsRead));
            Assert.That(root.GetProperty("pointsDrawn").GetInt32(), Is.EqualTo(drawn));
        });
    }

    [Test]
    public void Write_NoStream_Throws()
    {
        Assert.That(
            () => ChartSeriesReportJson.Write(default, null!),
            Throws.InstanceOf<ArgumentNullException>());
    }
}
