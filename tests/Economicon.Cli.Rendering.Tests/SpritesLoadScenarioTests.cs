// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The scenario <c>econ bench engine-render</c> runs, started and ticked the way the verb ticks it: the
/// frames it draws are the scene goal.md states, at its own size, and the report it hands back is that
/// frame's. A fixture of its own because it builds an App of the scenario's own, and SDL allows one in a
/// process at a time.
/// </summary>
[NonParallelizable]
public class SpritesLoadScenarioTests
{
    // Slow: a few frames of 100,000 sprites at 2,560 by 1,440 are milliseconds on a GPU and seconds on a
    // software one. The thousand measured frames and the budget are proved by the owner's own run
    // (work/m4-render-core/progress.md, T8), not here.
    [Test]
    [Category("Slow")]
    public void SpritesLoadScenario_StartedAndTicked_DrawsTheSceneAtItsOwnSizeAndReportsTheFrame()
    {
        using var engine = new EngineSuite();
        var scenario = engine.Scenarios()
            .Single(one => string.Equals(one.Name, EngineSuite.SpritesLoadName, StringComparison.Ordinal));

        var runTick = scenario.Start(TimeProvider.System);
        runTick(0);
        runTick(1);

        using var report = JsonDocument.Parse(scenario.LastTickJson?.Invoke() ?? "null");
        var frame = report.RootElement;
        Assert.Multiple(() =>
        {
            var unfinished = frame.GetProperty("unfinishedFrames").GetInt32();
            Assert.That(scenario.Counts?.Invoke()["peak-unfinished-frames"], Is.GreaterThanOrEqualTo(unfinished));
            Assert.That(frame.GetProperty("completedFrame").GetInt64(),
                Is.LessThan(frame.GetProperty("submittedFrame").GetInt64()));
            Assert.That(frame.GetProperty("cpuTimeToSubmitMilliseconds").GetDouble(), Is.GreaterThan(0));
            Assert.That(frame.GetProperty("batches").GetInt32(), Is.EqualTo(SpritesLoad.Textures));
            Assert.That(engine.SpritesLoadFramesRun, Is.EqualTo(2));
            Assert.That(engine.SpritesLoadSpritesDrawn, Is.EqualTo(2L * SpritesLoad.SceneSprites));
            Assert.That(frame.GetProperty("spritesDrawn").GetInt32(), Is.EqualTo(SpritesLoad.SceneSprites));
            Assert.That(frame.GetProperty("spritesSkipped").GetInt32(), Is.Zero);
            Assert.That(frame.GetProperty("drawCalls").GetInt32(), Is.EqualTo(SpritesLoad.Textures));
            Assert.That(frame.GetProperty("targetWidth").GetInt32(), Is.EqualTo(SpritesLoad.SceneWidth));
            Assert.That(frame.GetProperty("targetHeight").GetInt32(), Is.EqualTo(SpritesLoad.SceneHeight));
            Assert.That(scenario.Produced?.Invoke(), Does.Contain("over 2 frames on "));
        });
    }
}
