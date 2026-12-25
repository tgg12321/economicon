// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The scene that measures a frame beside the heaviest world the engine runs: full-size <c>core-load</c>
/// played through the host's loopback session on eight simulation workers, with a tick held open and a
/// snapshot taken every hundred ticks (work/m4-frame-bench/goal.md, <c>Heaviest tick</c>). Each test owns
/// SDL and the allocation counter for the life of its pass.
/// </summary>
[NonParallelizable]
public class HeaviestWorldScenarioTests
{
    // Frames enough that a pass is past its warm-up and well into measuring while a tick is held open, and
    // few enough that driving them by hand costs the test a fraction of a second.
    private const int FramesInsideTheHeldTick = 4_096;

    /// <summary>
    /// One measured pass, run the way the bench verb runs it: the window holds a heavy tick and a completed
    /// snapshot while the frames went on, every measured completion was consumed, and a frame allocated
    /// nothing. The pass judges its own counts, so a scene that missed its events, waited, lost a save or
    /// ran the wrong world fails here through <c>Faults</c>.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void HeaviestWorldGpu_OnePass_HoldsItsHeavyTickAndSnapshotInsideTheMeasuredFrames()
    {
        using var suite = new PresentationSuite();
        var scenario = suite.Scenarios().Single(
            one => string.Equals(one.Name, PresentationSuite.HeaviestWorldName, StringComparison.Ordinal));

        var measurement = ScenarioMeasurement.Of(scenario, TimeProvider.System);

        Assert.That(scenario.Faults!(), Is.Empty);
        Assert.That(measurement.AllocatedBytes, Is.Zero);
        using var json = JsonDocument.Parse(scenario.LastTickJson!());
        var report = json.RootElement;
        var frames = report.GetProperty("measuredFrames").GetInt32();
        var heavy = report.GetProperty("heavyTicks").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            // The world, its workers and the scheduler's own count of them, with the frame thread among none
            // of them: the host's earlier rows run two workers, and inheriting that silently is what the
            // goal's *Heaviest tick* forbids.
            Assert.That(report.GetProperty("workers").GetInt32(), Is.EqualTo(HeaviestWorldLoad.Workers));
            Assert.That(
                report.GetProperty("schedulerParticipants").GetInt32(), Is.EqualTo(HeaviestWorldLoad.Workers));
            Assert.That(report.GetProperty("frameThreadIsASimulationWorker").GetBoolean(), Is.False);
            Assert.That(report.GetProperty("appliedRate").GetInt32(), Is.EqualTo(HeaviestWorldLoad.Rate));
            Assert.That(
                report.GetProperty("liveEntityCount").GetInt32(), Is.EqualTo(CoreLoadModule.ScenarioEntities));

            // The window: at least the frames the acceptance asks for, every one of them showing a published
            // tick, none of them waiting, and each completion consumed exactly once.
            Assert.That(frames, Is.GreaterThanOrEqualTo(HeaviestWorldLoad.Measured));
            Assert.That(report.GetProperty("measuredCompletions").GetInt32(), Is.EqualTo(frames));
            Assert.That(report.GetProperty("framesWithNoPublicationTick").GetInt32(), Is.Zero);
            Assert.That(report.GetProperty("frameWaits").GetInt32(), Is.Zero);
            Assert.That(report.GetProperty("publicationWaits").GetInt64(), Is.Zero);
            Assert.That(report.GetProperty("simWaits").GetInt64(), Is.Zero);
            Assert.That(report.GetProperty("completedTicksInTheWindow").GetInt64(), Is.Positive);
            Assert.That(report.GetProperty("firstShownTick").GetInt64(), Is.Positive);
            Assert.That(
                report.GetProperty("lastShownTick").GetInt64(),
                Is.GreaterThan(report.GetProperty("firstShownTick").GetInt64()));

            // The heavy ticks the window held, each at least as long as the scene says and listed with the
            // tick it fell on, and the snapshots it took, written in full and read back through the reader.
            Assert.That(report.GetProperty("heavyTicksInTheWindow").GetInt32(), Is.Positive);
            Assert.That(heavy, Is.Not.Empty);
            Assert.That(
                heavy.Select(tick => tick.GetProperty("durationMilliseconds").GetDouble()),
                Is.All.GreaterThanOrEqualTo(HeaviestWorldLoad.HeavyTickLength.TotalMilliseconds));
            Assert.That(heavy.Select(tick => tick.GetProperty("tick").GetInt64()), Is.All.Positive);
            Assert.That(report.GetProperty("savesTakenInTheWindow").GetInt32(), Is.Positive);
            Assert.That(report.GetProperty("savesRefused").GetInt64(), Is.Zero);
            Assert.That(
                report.GetProperty("savesWritten").GetInt64(),
                Is.EqualTo(report.GetProperty("savesTaken").GetInt32()));
            Assert.That(report.GetProperty("keptSaveBytes").GetInt64(), Is.Positive);
            Assert.That(
                report.GetProperty("keptSaveReadBack").GetProperty("storeCount").GetInt32(), Is.Positive);

            // The compressing and the writing are off the simulation thread, which is what a save of
            // milliseconds beside a frame of microseconds says.
            Assert.That(report.GetProperty("slowestSaveNanoseconds").GetInt64(), Is.Positive);
        });

        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"{PresentationSuite.HeaviestWorldName}: {frames} measured frames, median {measurement.MedianNanoseconds / 1e6:F4} ms, p99 {measurement.Percentile99Nanoseconds / 1e6:F4} ms, maximum {measurement.MaximumNanoseconds / 1e6:F4} ms, {measurement.Hitches} hitches"));
    }

    /// <summary>
    /// A tick held open does not stop the frames or the publication reads: with the hold long enough to
    /// drive frames through by hand, the simulation cannot reach its next tick, and every frame still draws
    /// the publication of the tick before it without waiting. The simulation's progress and the world's size
    /// are read off the world itself, not inferred from how long any of it took
    /// (goal.md, <c>Heaviest tick</c>, the controlled tests).
    /// </summary>
    [Test]
    [Category("Slow")]
    public void HeaviestWorld_WhileATickIsHeldOpen_KeepsDrawingThePublicationWithoutWaiting()
    {
        // Long enough that no machine finishes the frames below before the hold ends, so nothing here races: a
        // hosted machine that draws in software took over a minute for them. Disposing the load ends the hold.
        using var load = new HeaviestWorldLoad(
            PresentationSuite.HostFramesInFlight, HeaviestWorldLoad.HeavyEveryTicks, TimeSpan.FromMinutes(30));
        var run = load.Start(TimeProvider.System);

        var framesBeforeTheHold = DriveUntil(run, () => load.HeavyTicksStarted > 0);
        var tickWhenHeld = load.SessionTick;

        // The tick can be held before a frame has read the publication it follows, or before the warm-up is over
        // and a frame's tick is kept at all, so what is on screen is read after a warm-up's worth of frames more.
        framesBeforeTheHold = DriveFrames(run, framesBeforeTheHold, HeaviestWorldLoad.Warmup + 1);
        var shownWhenHeld = load.LastShownTick;
        var framesDrawn = DriveFrames(run, framesBeforeTheHold, FramesInsideTheHeldTick);

        Assert.Multiple(() =>
        {
            // The simulation really ran while the frames before the hold were drawn: a hundred ticks of
            // full-size core-load, through the session, with the world still its own size.
            Assert.That(tickWhenHeld, Is.GreaterThan(HeaviestWorldLoad.HeavyEveryTicks));
            Assert.That(load.LiveEntityCount, Is.EqualTo(CoreLoadModule.ScenarioEntities));

            // And it is inside the held tick now: it has begun one and finished none of them, so the tick it
            // would run next cannot have moved.
            Assert.That(load.HeavyTicksStarted, Is.EqualTo(1));
            Assert.That(load.HeavyTicksFinished, Is.Zero);
            Assert.That(load.SessionTick, Is.EqualTo(tickWhenHeld));

            // The frames went on through it, each one reading the publication of the tick before the hold,
            // and none of them waited for the simulation or for its own submission.
            Assert.That(framesDrawn, Is.EqualTo(framesBeforeTheHold + FramesInsideTheHeldTick));
            Assert.That(shownWhenHeld, Is.Positive);
            Assert.That(load.LastShownTick, Is.EqualTo(shownWhenHeld));
            Assert.That(load.FramesWithNoPublicationTick, Is.Zero);
            Assert.That(load.FrameWaits, Is.Zero);
            Assert.That(load.PublicationWaits, Is.Zero);
        });
    }

    // Frames driven by hand rather than measured: what these tests read is what the simulation and the views
    // did while they were drawn, not how long any of them took.
    private static int DriveUntil(Action<long> run, Func<bool> done)
    {
        var frame = 0;
        while (!done())
        {
            run(frame++);
            Assert.That(frame, Is.LessThan(HeaviestWorldLoad.MostMeasured), "The held tick never began.");
        }

        return frame;
    }

    private static int DriveFrames(Action<long> run, int from, int frames)
    {
        var frame = from;
        for (var drawn = 0; drawn < frames; drawn++)
        {
            run(frame++);
        }

        return frame;
    }
}
