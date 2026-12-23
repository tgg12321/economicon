// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The bind-load scene in the shape goal.md's <c>Performance</c> gives it - 10,000 entities publishing a row
/// of 8 columns, 1,000 of those rows changed a tick - with the simulation on its own thread and the frame
/// binding what it published. Drawn in a small window, because the window's size changes how many rows a
/// frame lays out, not what binding one costs; the full size is the owner's run (T9). A fixture of its own
/// because it opens a GPU device, and SDL allows one in a process at a time.
/// </summary>
[NonParallelizable]
public class BindLoadScenarioTests
{
    private const int Rate = 40;
    private const int SmallWidth = 640;
    private const int SmallHeight = 240;

    // The first frame to bind a published row fills the bound list's buffers, so the measured frames start
    // after two frames have done it. Frames are far shorter than a tick at 40 a second, so most of them find
    // nothing new to take; the limit is what a frame this long needs on the slowest machine, not a budget.
    private const int BoundFramesBeforeMeasuring = 2;
    private const int MostWarmUpFrames = 4_000;
    private const int MeasuredFrames = 200;

    [Test]
    [Category("Slow")]
    public void BindLoadScene_DrawnWhileItsSimulationRuns_BindsThePublishedRowsAndAllocatesNothingAFrame()
    {
        using var scene = new BindLoad(
            BindLoadModule.ScenarioRows, BindLoadModule.ScenarioChangedPerTick, Rate, SmallWidth, SmallHeight);
        scene.Start();
        var warmUpFrames = 0;
        while (scene.FramesWithNewRows < BoundFramesBeforeMeasuring && warmUpFrames < MostWarmUpFrames)
        {
            scene.Frame();
            warmUpFrames++;
        }

        Assert.That(scene.FramesWithNewRows, Is.GreaterThanOrEqualTo(BoundFramesBeforeMeasuring));
        var bound = scene.FramesWithNewRows;

        var bytes = Testing.Allocation.Measure(1, MeasuredFrames, _ => scene.Frame());

        Assert.That(bytes, Is.Zero);
        Assert.That(scene.FramesWithNewRows, Is.GreaterThan(bound), "No measured frame took a publication.");
        Assert.That(scene.Faults(), Is.Empty);
    }

    [Test]
    [Category("Slow")]
    public void BindLoadScene_Reported_SaysWhatItsFramesBoundBesideTheHostsOwnFrameNumbers()
    {
        using var scene = new BindLoad(
            BindLoadModule.ScenarioRows, BindLoadModule.ScenarioChangedPerTick, Rate, SmallWidth, SmallHeight);
        scene.Start();
        var frames = 0;
        while (scene.FramesWithNewRows < BoundFramesBeforeMeasuring && frames < MostWarmUpFrames)
        {
            scene.Frame();
            frames++;
        }

        var reported = scene.Report();
        TestContext.Out.WriteLine(reported);
        using var json = JsonDocument.Parse(reported);
        var report = json.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("rows").GetInt32(), Is.EqualTo(BindLoadModule.ScenarioRows));
            Assert.That(report.GetProperty("columns").GetInt32(), Is.EqualTo(8));
            Assert.That(
                report.GetProperty("changedPerTick").GetInt32(),
                Is.EqualTo(BindLoadModule.ScenarioChangedPerTick));
            Assert.That(report.GetProperty("requestedRate").GetInt32(), Is.EqualTo(Rate));
            Assert.That(report.GetProperty("frames").GetInt64(), Is.EqualTo(frames));
            Assert.That(report.GetProperty("framesWithNewRows").GetInt64(), Is.Positive);
            Assert.That(report.GetProperty("bindingChanges").GetInt64(), Is.Positive);
            Assert.That(report.GetProperty("rowsCompared").GetInt64(), Is.Positive);
            Assert.That(report.GetProperty("rowsRebuilt").GetInt64(), Is.Positive);
            Assert.That(report.GetProperty("publicationWaits").GetInt64(), Is.Zero);
            Assert.That(report.GetProperty("simWaits").GetInt64(), Is.Zero);
            Assert.That(report.GetProperty("lastFrame").GetInt64(), Is.GreaterThanOrEqualTo(0));
        });

        // The host's own frame report carries the same binding numbers for the last frame alone, which is the
        // path a game and an agent read them through (goal.md, Visibility).
        var frame = report.GetProperty("frame");
        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("bindingChanges").GetInt32(), Is.GreaterThanOrEqualTo(0));
            Assert.That(frame.GetProperty("rowsCompared").GetInt32(), Is.GreaterThanOrEqualTo(0));
            Assert.That(frame.GetProperty("rowsRebuilt").GetInt32(), Is.GreaterThanOrEqualTo(0));
        });
    }
}
