// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Mercator.Core;
using NUnit.Framework;

namespace Mercator.Cli.Rendering.Tests;

/// <summary>
/// The lit planet scene at the 400,002 cells the goal states its budget at, in both its measured shapes:
/// the records prepared on the frame and prepared off it. Slow: the shape alone is a hundred megabytes the
/// GPU has to be given before the first frame.
/// </summary>
[NonParallelizable]
public class PlanetLoadTestsFullSize
{
    /// <summary>The cells the measured planet holds, which the goal names (goal.md, *Performance*).</summary>
    private const int Cells = 400_002;

    // Frames each case runs: enough that several full sets have been handed over and arrived at the measured
    // pace of a set every five frames or so, and few enough that a hundred-megabyte shape is raised twice in
    // a tolerable time.
    private const int Frames = 24;

    // The scene's own limits, which the goal states: a median of 3 ms, a 99th percentile of the 6.9 ms frame
    // a game at 144 fps has and no frame over twice it.
    private static readonly TickBudget TheGoalsFrame = new(
        TimeSpan.FromMilliseconds(3), TimeSpan.FromMilliseconds(6.9), TimeSpan.FromMilliseconds(13.9));

    [TestCase(PresentationSuite.PlanetLoadName, Cells)]
    [TestCase(PresentationSuite.PlanetLoadOffTheFrameName, 0)]
    [Category("Slow")]
    public void PlanetLoad_OfTheMeasuredScene_TurnsFourHundredThousandCellsAndReplacesThemAll(
        string name, int checkedOnTheThreadThatDraws)
    {
        using var suite = new PresentationSuite();
        var scene = Scene(suite, name);
        Assert.Multiple(() =>
        {
            Assert.That(scene.MeasuredTicks, Is.GreaterThanOrEqualTo(1_000), "measured frames the goal asks for");
            Assert.That(scene.Budget, Is.EqualTo(TheGoalsFrame));
            Assert.That(scene.MayAllocate, Is.False);
            Assert.That(scene.BytesAllowedPerTick, Is.Zero);
            Assert.That(scene.SavePicture, Is.Not.Null, "the picture econ bench --pictures saves");
        });

        var tick = scene.Start(TimeProvider.System);
        RunFrames(tick, Frames);

        Assert.That(scene.Produced!(), Does.StartWith($"{Cells} cells and 4799996 triangles over {Frames} frames, "));
        Assert.That(scene.Produced!(), Does.Contain($"full replacements of {Cells * 12} bytes"));

        // Which of the two shapes really ran, read off the bench report alone: the shape a game runs checks
        // none of its records on the thread that draws, and the one that prepares on the frame checks all of
        // them there (goal.md, *Done when*).
        Assert.That(
            scene.Produced!(),
            Does.Contain($"{checkedOnTheThreadThatDraws} records checked on the thread that draws"));
        using var frameJson = JsonDocument.Parse(scene.LastTickJson!());
        var report = frameJson.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("meshInstancesDrawn").GetInt32(), Is.EqualTo(1));
            Assert.That(report.GetProperty("meshInstancesSkipped").GetInt32(), Is.Zero);
            Assert.That(report.GetProperty("meshesPending").GetInt32(), Is.Zero);
            Assert.That(report.GetProperty("meshUploadedBytes").GetInt32(), Is.Zero, "mesh bytes a measured frame carries");
            Assert.That(report.GetProperty("cellsInRecordSets").GetInt32(), Is.EqualTo(Cells));
            Assert.That(report.GetProperty("targetWidth").GetInt32(), Is.EqualTo(PlanetLoad.SceneWidth));
            Assert.That(report.GetProperty("targetHeight").GetInt32(), Is.EqualTo(PlanetLoad.SceneHeight));
        });
    }

    // The whole point of the measured shape a game runs, at the size the budget is stated at: a frame hands
    // 400,002 records over and checks none of them itself, and the packing really ran on another thread. The
    // 642-cell fixture holds the same claim (PlanetLoadOffTheFrameTests); this one holds it where the per-cell
    // work is heavy enough to break the budget if it ever came back to the frame (goal.md, *Done when*).
    [Test]
    [Category("Slow")]
    public void PlanetLoad_OfTheMeasuredSceneOffTheFrame_ChecksNoneOfItsRecordsOnTheThreadThatDraws()
    {
        using var suite = new PresentationSuite();
        var scene = Scene(suite, PresentationSuite.PlanetLoadOffTheFrameName);

        var tick = scene.Start(TimeProvider.System);
        RunFrames(tick, Frames);

        using var frameJson = JsonDocument.Parse(scene.LastTickJson!());
        var report = frameJson.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("cellRecordsCheckedOnTheFrameThread").GetInt32(), Is.Zero);
            Assert.That(
                report.GetProperty("cellRecordsPackedOnThread").GetInt32(),
                Is.Not.EqualTo(report.GetProperty("frameThread").GetInt32()),
                "the thread that packed the records against the thread that drew");
            Assert.That(report.GetProperty("cellRecordHandOversRefused").GetInt32(), Is.Zero);
        });

        Assert.That(scene.Produced!(), Does.Contain($"full replacements of {Cells * 12} bytes"));
    }

    private static BenchmarkScenario Scene(PresentationSuite suite, string name) =>
        suite.Scenarios().Single(scene => string.Equals(scene.Name, name, StringComparison.Ordinal));

    private static void RunFrames(Action<long> tick, int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            tick(frame);
        }
    }
}
