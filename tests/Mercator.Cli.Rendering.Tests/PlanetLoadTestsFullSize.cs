// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Mercator.Core;
using NUnit.Framework;

namespace Mercator.Cli.Rendering.Tests;

/// <summary>
/// The lit planet scene at the 400,002 cells the goal states its budget at. Slow: the shape alone is a
/// hundred megabytes the GPU has to be given before the first frame.
/// </summary>
[NonParallelizable]
public class PlanetLoadTestsFullSize
{
    /// <summary>The cells the measured planet holds, which the goal names (goal.md, *Performance*).</summary>
    private const int Cells = 400_002;

    // The scene's own limits, which the goal states: a median of 3 ms, a 99th percentile of the 6.9 ms frame
    // a game at 144 fps has and no frame over twice it.
    private static readonly TickBudget TheGoalsFrame = new(
        TimeSpan.FromMilliseconds(3), TimeSpan.FromMilliseconds(6.9), TimeSpan.FromMilliseconds(13.9));

    [Test]
    [Category("Slow")]
    public void PlanetLoad_OfTheMeasuredScene_TurnsFourHundredThousandCellsAndReplacesThemAll()
    {
        using var suite = new PresentationSuite();
        var scene = suite.Scenarios().Single(s => string.Equals(s.Name, "presentation:planet-load", StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(scene.MeasuredTicks, Is.GreaterThanOrEqualTo(1_000), "measured frames the goal asks for");
            Assert.That(scene.Budget, Is.EqualTo(TheGoalsFrame));
            Assert.That(scene.MayAllocate, Is.False);
            Assert.That(scene.BytesAllowedPerTick, Is.Zero);
            Assert.That(scene.SavePicture, Is.Not.Null, "the picture econ bench --pictures saves");
        });

        var tick = scene.Start(TimeProvider.System);
        for (var frame = 0; frame < 24; frame++)
        {
            tick(frame);
        }

        Assert.That(scene.Produced!(), Does.StartWith($"{Cells} cells and 1599996 triangles over 24 frames, "));
        Assert.That(scene.Produced!(), Does.Contain($"full replacements of {Cells * 12} bytes"));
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
}
