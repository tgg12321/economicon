// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The text scenario <c>econ bench presentation</c> runs, started and ticked the way the verb ticks it: the
/// frames it draws are the scene goal.md states, at its own size, and the report it hands back carries both
/// the frame's numbers and the text fields beside them. A fixture of its own because it builds an App of the
/// scenario's own, and SDL allows one in a process at a time.
/// </summary>
[NonParallelizable]
public class TextLoadScenarioTests
{
    // Slow: the first tick fills the atlas with every glyph of the scene before it draws, and a frame of
    // 20,000 glyphs at 2,560 by 1,440 is milliseconds on a GPU and far more on a software one. The thousand
    // measured frames and the budget are proved by the owner's own run (progress.md, T10), not here.
    [Test]
    [Category("Slow")]
    public void TextLoadScenario_StartedAndTicked_DrawsTheSceneAtItsOwnSizeAndReportsItsTextBesideTheFrame()
    {
        using var presentation = new PresentationSuite();
        var scenario = presentation.Scenarios()
            .Single(one => string.Equals(one.Name, PresentationSuite.TextLoadName, StringComparison.Ordinal));

        var runTick = scenario.Start(TimeProvider.System);
        runTick(0);
        runTick(1);

        using var report = JsonDocument.Parse(scenario.LastTickJson?.Invoke() ?? "null");
        var frame = report.RootElement.GetProperty("frame");
        var text = report.RootElement.GetProperty("text");
        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("targetWidth").GetInt32(), Is.EqualTo(TextLoad.SceneWidth));
            Assert.That(frame.GetProperty("targetHeight").GetInt32(), Is.EqualTo(TextLoad.SceneHeight));
            Assert.That(frame.GetProperty("spritesDrawn").GetInt32(), Is.EqualTo(TextLoad.Glyphs));
            Assert.That(frame.GetProperty("spritesSkipped").GetInt32(), Is.Zero);

            // The text fields the report carries beside the frame's: every glyph of the scene drawn, none
            // left waiting, and the atlas holding them all (goal.md, *Visibility*).
            Assert.That(text.GetProperty("glyphsDrawn").GetInt32(), Is.EqualTo(TextLoad.Glyphs));
            Assert.That(text.GetProperty("glyphsPending").GetInt32(), Is.Zero);
            Assert.That(text.GetProperty("atlas").GetProperty("refills").GetInt32(), Is.Zero);

            // The glyphs the pass drew and what it drew them on, in the field a scenario says what it
            // produced in: a frame that drew fewer would leave the count short.
            Assert.That(presentation.TextLoadFramesRun, Is.EqualTo(2));
            Assert.That(presentation.TextLoadGlyphsDrawn, Is.EqualTo(2L * TextLoad.Glyphs));
            Assert.That(scenario.Produced?.Invoke(), Does.Contain("over 2 frames from 2 fonts on "));
        });
    }

    // Slow for the same reason, and the whole point of it: one pass of the suite starts its scenarios one
    // after another, and each of them owns SDL for the life of its pass.
    [Test]
    [Category("Slow")]
    public void Scenarios_StartedOneAfterAnother_EachGetSdlFromThePassBeforeThem()
    {
        using var presentation = new PresentationSuite();
        var scenarios = presentation.Scenarios();

        foreach (var scenario in scenarios)
        {
            var runTick = scenario.Start(TimeProvider.System);
            runTick(0);
        }

        // The last one to start is the one that ran: every scenario of the suite got as far as a tick, which
        // is what a pass of the verb does with them.
        Assert.That(presentation.TextLoadFramesRun, Is.EqualTo(1));
    }
}
