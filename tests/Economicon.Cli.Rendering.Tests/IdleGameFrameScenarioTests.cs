// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The idle game's own drawn scene, <c>idle:game-frame</c>: the game's real screens over the thousand
/// workshops the epic calls a normal game, drawn at 2560x1440 against design section 9's frame
/// (work/m7-sample-game/goal.md, <c>Performance</c>). The pass owns SDL and the allocation counter for its
/// own life, as the engine's drawn scenes' passes do.
/// </summary>
[NonParallelizable]
public class IdleGameFrameScenarioTests
{
    /// <summary>
    /// One measured pass, run the way the bench verb runs it: every measured frame drew the whole yard from
    /// a published tick of the game, the game went on publishing while they drew, the screen stayed whole in
    /// its own look, and neither the thread that draws nor the thread that rasterizes glyphs allocated a
    /// byte. The scene judges its own counts, so a pass that drew a half-built game fails here through
    /// <c>Faults</c>.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void IdleGameFrameGpu_OnePass_DrawsTheWholeGameFromItsOwnPublicationsWithNoByteAllocated()
    {
        using var idle = new IdleGameSuite();
        var scenario = idle.Scenarios().Single(
            one => string.Equals(one.Name, IdleGameSuite.GameFrameName, StringComparison.Ordinal));

        var measurement = ScenarioMeasurement.Of(scenario, TimeProvider.System);

        Assert.That(scenario.Faults!(), Is.Empty);

        // Zero bytes over the measured frames, on the thread that draws and on the glyph thread beside it:
        // the promise the goal makes about a frame of a game (.claude/rules/performance.md).
        Assert.That(measurement.AllocatedBytes, Is.Zero);
        using var json = JsonDocument.Parse(scenario.LastTickJson!());
        var report = json.RootElement;
        var frames = report.GetProperty("measuredFrames");
        var game = report.GetProperty("game");
        var screen = report.GetProperty("screen");
        Assert.Multiple(() =>
        {
            // The frame the budget is a promise about, drawn on a real device at the game's own queue depth.
            Assert.That(report.GetProperty("width").GetInt32(), Is.EqualTo(2560));
            Assert.That(report.GetProperty("height").GetInt32(), Is.EqualTo(1440));
            Assert.That(report.GetProperty("backend").GetString(), Is.Not.Empty);
            Assert.That(scenario.MeasuredUnder!(), Does.Contain("2560x1440"));

            // The game as a player has it: its own packs, the generated crowd pack over them, and every one
            // of the thousand workshops standing and drawn.
            Assert.That(game.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()),
                Is.SupersetOf(["idle", "idle.look", "idle.screens", "idle.keys", "idlegamenormal"]));
            Assert.That(game.GetProperty("workshopsStanding").GetInt32(), Is.EqualTo(1_000));
            Assert.That(game.GetProperty("workshopsDrawn").GetInt32(), Is.EqualTo(1_000));
            Assert.That(game.GetProperty("publicationWaits").GetInt64(), Is.Zero);

            // One of the game's own screens, in the look and wording its packs gave it, with every glyph its
            // words asked for already rasterized and sprites of its own in the frame.
            Assert.That(screen.GetProperty("shown").GetString(), Is.EqualTo("idle.screens:workshops"));
            Assert.That(screen.GetProperty("look").GetString(), Is.EqualTo("idle.screens:dusk"));
            Assert.That(screen.GetProperty("widgets").GetInt32(), Is.Positive);
            Assert.That(screen.GetProperty("glyphsDrawn").GetInt32(), Is.Positive);
            Assert.That(screen.GetProperty("glyphsPending").GetInt32(), Is.Zero);
            Assert.That(screen.GetProperty("spritesDrawn").GetInt32(), Is.Positive);

            // The window: the frames the epic asks for, each consumed exactly once, none of them waiting on
            // the GPU for its own submission, and the game ticking on while they drew.
            Assert.That(
                frames.GetProperty("measuredFrames").GetInt32(),
                Is.EqualTo(IdleGameFrameLoad.Measured));
            Assert.That(
                frames.GetProperty("completions").GetInt32(), Is.EqualTo(IdleGameFrameLoad.Measured));
            Assert.That(frames.GetProperty("framesWithNoPublicationTick").GetInt32(), Is.Zero);
            Assert.That(frames.GetProperty("framesShortOfTheYard").GetInt32(), Is.Zero);
            Assert.That(frames.GetProperty("frameWaits").GetInt32(), Is.Zero);
            Assert.That(
                frames.GetProperty("lastShownTick").GetInt64(),
                Is.GreaterThan(frames.GetProperty("firstShownTick").GetInt64()));

            // The slowest frame of the pass, as it was submitted: it drew the yard and the screen over it,
            // which is what says the measured times are of the game's frame and not of an empty one.
            Assert.That(
                frames.GetProperty("slowestCompletedFrame").GetProperty("spritesDrawn").GetInt32(),
                Is.GreaterThanOrEqualTo(1_000));
            Assert.That(
                frames.GetProperty("slowestCompletedFrame").GetProperty("shownTick").GetInt64(),
                Is.Not.Negative);
        });
    }
}
