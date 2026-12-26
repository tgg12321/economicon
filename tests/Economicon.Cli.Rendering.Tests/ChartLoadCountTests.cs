// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// What a frame of the chart scene reads and draws at the series size the budget names: sixteen series of a
/// hundred thousand points in a 2560 by 1440 target, where the limit that keeps the frame affordable is that
/// a series hands the renderer at most two points for each pixel column of the plot, whatever it holds
/// (work/m5-charts/goal.md, <c>Performance</c>). No timing is taken here: that is held until the owner lifts
/// the pause on heavy performance work.
/// </summary>
// Slow because the sixteen rings hold 1.6 million points between them and the target is a full screen. One
// App at a time in a process, so this fixture never runs beside another that makes one.
[TestFixture]
[NonParallelizable]
[Category("Slow")]
public sealed class ChartLoadCountTests
{
    private ChartLoad _load = null!;

    [OneTimeSetUp]
    public void StartTheScene() => _load = ChartLoad.Full();

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load?.Dispose();

    [Test]
    public void RunTick_AtTheFullSeriesSize_DrawsAtMostTwoPointsASeriesAPixelColumn()
    {
        _load.BeforeTick();
        _load.RunTick();

        using var json = JsonDocument.Parse(_load.LastFrameJson);
        var frame = json.RootElement;
        var columns = frame.GetProperty("plotColumns").GetInt32();

        // The whole count, so a detailed run of the slow tier shows what the full-size scene held and drew.
        TestContext.Out.WriteLine(_load.LastFrameJson);

        Assert.Multiple(() =>
        {
            Assert.That(
                frame.GetProperty("pointsHeld").GetInt32(),
                Is.EqualTo((ChartLoad.SeriesCount * ChartLoad.PointsPerSeries) + ChartLoad.BarCount),
                "sixteen full rings and the bars beside them");
            Assert.That(columns, Is.GreaterThan(0), "the plot's own pixel columns");
            Assert.That(
                frame.GetProperty("mostPointsDrawnInASeries").GetInt32(),
                Is.InRange(1, 2 * columns),
                "the busiest series");
            Assert.That(
                frame.GetProperty("pointsDrawn").GetInt32(),
                Is.InRange(1, (ChartLoad.SeriesCount * 2 * columns) + ChartLoad.BarCount),
                "every series and every bar");
            Assert.That(frame.GetProperty("segments").GetInt32(), Is.GreaterThan(0), "the lines it wrote");
            Assert.That(frame.GetProperty("uiDrawCalls").GetInt32(), Is.GreaterThan(0), "the interface pass");
        });
    }

    [Test]
    public void RunTick_AtTheFullSeriesSize_ReadsTheArrivingPointAndTheOneItPushesOut()
    {
        _load.BeforeTick();
        _load.RunTick();

        using var json = JsonDocument.Parse(_load.LastFrameJson);
        var frame = json.RootElement;

        // The reduction exists so that a frame does not read 1.6 million points to draw a few thousand: a
        // steady frame reads the point it appends and the one that leaves the ring, and the bars it is handed.
        Assert.That(
            frame.GetProperty("pointsRead").GetInt32(),
            Is.EqualTo((2 * ChartLoad.SeriesCount) + ChartLoad.BarCount));
    }
}
