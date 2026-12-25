// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The chart scene at a series size the fast tier can run: the same sixteen growing series and two hundred
/// bars as the full-size scene, through the same code, drawn into a small offscreen target
/// (work/m5-charts/goal.md, <c>Performance</c>). One fixture with one scene, because only one <c>App</c> may
/// exist in a process at a time.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ChartLoadTests
{
    // A series size and a target a fast test can run on a PC the owner is gaming on: the rings are full and
    // every frame still drops a point to make room for the one it appends, which is the state the full-size
    // scene measures in. The 16 series of 100,000 points at 2560x1440 are the benchmark's, not a test's.
    private const int PointsPerSeries = 2_000;
    private const int AreaWidth = 320;
    private const int AreaHeight = 192;
    private const int WarmUpFrames = 2;
    private const int MeasuredFrames = 8;

    private ChartLoad _load = null!;
    private string _jsonBeforeTheFirstFrame = null!;

    [OneTimeSetUp]
    public void StartTheScene()
    {
        _load = ChartLoad.AtSize(PointsPerSeries, AreaWidth, AreaHeight);
        _jsonBeforeTheFirstFrame = _load.LastFrameJson;
    }

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load?.Dispose();

    [Test]
    public void LastFrameJson_BeforeTheFirstFrame_IsTheJsonNull() =>
        Assert.That(_jsonBeforeTheFirstFrame, Is.EqualTo("null"));

    [Test]
    public void RunTick_FrameAfterFrameWhileEverySeriesGrows_AllocatesNothing()
    {
        var appendedFirst = _load.PointsAppended;

        var allocated = Allocation.MeasureEveryThread(
            WarmUpFrames, MeasuredFrames, RunAFrame, () => _load.BytesTheOtherThreadsAllocated);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero, "the frame thread");
            Assert.That(allocated.OnOtherThreads, Is.Zero, "the other threads");
            Assert.That(
                _load.PointsAppended - appendedFirst,
                Is.EqualTo((long)(WarmUpFrames + MeasuredFrames) * ChartLoad.SeriesCount),
                "a point appended to every series every frame");
        });
    }

    [Test]
    public void LastFrameJson_AfterAFrame_ReportsWhatTheChartsHeldReadAndDrew()
    {
        RunAFrame(0);

        using var json = JsonDocument.Parse(_load.LastFrameJson);
        var frame = json.RootElement;

        // The scene's own report, so a detailed test run shows what it held and drew.
        TestContext.Out.WriteLine(_load.LastFrameJson);

        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("seriesCount").GetInt32(), Is.EqualTo(ChartLoad.SeriesCount));
            Assert.That(frame.GetProperty("bars").GetInt32(), Is.EqualTo(ChartLoad.BarCount));
            Assert.That(
                frame.GetProperty("pointsHeld").GetInt32(),
                Is.EqualTo((ChartLoad.SeriesCount * PointsPerSeries) + ChartLoad.BarCount),
                "every ring full, and the bars beside them");
            Assert.That(frame.GetProperty("pointsRead").GetInt32(), Is.GreaterThan(0));
            Assert.That(frame.GetProperty("pointsDrawn").GetInt32(), Is.GreaterThan(0));
            Assert.That(frame.GetProperty("segments").GetInt32(), Is.GreaterThan(0));
            Assert.That(frame.GetProperty("uiDrawCalls").GetInt32(), Is.GreaterThan(0));
        });
    }

    [Test]
    public void RunTick_AtTheReducedSize_DrawsAtMostTwoPointsASeriesAPixelColumn()
    {
        RunAFrame(0);

        using var json = JsonDocument.Parse(_load.LastFrameJson);
        var frame = json.RootElement;
        var columns = frame.GetProperty("plotColumns").GetInt32();

        Assert.Multiple(() =>
        {
            Assert.That(columns, Is.GreaterThan(0), "the plot's own pixel columns");
            Assert.That(
                frame.GetProperty("mostPointsDrawnInASeries").GetInt32(),
                Is.InRange(1, 2 * columns),
                "the busiest series");
        });
    }

    [Test]
    public void TheScenesShape_IsTheOneTheBudgetWasMeasuredOn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ChartLoad.SeriesCount, Is.EqualTo(16));
            Assert.That(ChartLoad.PointsPerSeries, Is.EqualTo(100_000));
            Assert.That(ChartLoad.BarCount, Is.EqualTo(200));
            Assert.That(ChartLoad.SceneWidth, Is.EqualTo(2_560));
            Assert.That(ChartLoad.SceneHeight, Is.EqualTo(1_440));
        });
    }

    [TestCase(1, TestName = "AtSize_WithASeriesOfOnePoint_IsRefused")]
    [TestCase(0, TestName = "AtSize_WithNoPoints_IsRefused")]
    public void AtSize_WithFewerPointsThanASeriesNeeds_IsRefused(int pointsPerSeries) =>
        Assert.That(
            () => ChartLoad.AtSize(pointsPerSeries, AreaWidth, AreaHeight),
            Throws.TypeOf<ArgumentOutOfRangeException>());

    private void RunAFrame(int number)
    {
        _load.BeforeTick();
        _load.RunTick();
    }
}
