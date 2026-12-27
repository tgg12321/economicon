// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The idle game's own benchmark suite, <c>econ bench idle</c>: a tick of the whole game over the hundred
/// thousand workshops the goal measures a tick at (work/m7-idle-rules/goal.md, *Performance*), and eight
/// hours of time away caught up in a normal game through the game's own bounded slices. A suite of its own,
/// as the rendering one is, because a game's scenarios are not the engine's: a pass of <c>engine</c> must not
/// spend minutes on a game's world.
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class IdleGameBenchTests
{
    [Test]
    public void Scenarios_TheIdleGamesSuite_HoldTheWholeGameOverAHundredThousandWorkshops()
    {
        using var idle = new IdleGameSuite();

        var scenario = idle.Scenarios().First();

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Name, Is.EqualTo("idle:game-load"));
            Assert.That(scenario.WarmUpTicks, Is.EqualTo(100));
            Assert.That(scenario.MeasuredTicks, Is.EqualTo(1_001));

            // A tick of a simulation allocates nothing, and this one is held to that with no allowance.
            Assert.That(scenario.MayAllocate, Is.False);
            Assert.That(scenario.BytesAllowedPerTick, Is.Zero);
        });
    }

    [Test]
    public void Scenarios_TheIdleGamesSuite_HoldEightHoursOfTimeAwayInTheGamesOwnSlices()
    {
        using var idle = new IdleGameSuite();

        var scenario = idle.Scenarios().Last();

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Name, Is.EqualTo("idle:catch-up"));

            // Eight hours at twenty ticks a second is 576,000 ticks, which the game's own slice of 200 cuts
            // into 2,880: one warm-up slice and the rest measured, so a pass catches up the whole absence
            // and not one tick more.
            Assert.That(IdleGameSuite.TicksAway, Is.EqualTo(576_000));
            Assert.That(IdleGameSuite.SlicesAway, Is.EqualTo(2_880));
            Assert.That(scenario.WarmUpTicks, Is.EqualTo(1));
            Assert.That(scenario.MeasuredTicks, Is.EqualTo(2_879));

            // A catch-up runs the ticks of a simulation, so it allocates nothing, with no allowance.
            Assert.That(scenario.MayAllocate, Is.False);
            Assert.That(scenario.BytesAllowedPerTick, Is.Zero);
        });
    }

    // 1,101 ticks over a hundred thousand workshops are well past the fast tier in a Debug build.
    [Test]
    [Category("Slow")]
    public void Bench_TheIdleGamesSuite_RunsEveryTickOfTheGame_OverEveryWorkshopWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        // A standing clock: every tick reads as no time at all, so nothing here is judged on the speed of the
        // machine the tests run on, and the scenario is held to a baseline of the same nothing. The owner's
        // own timing run is what judges the budget (progress.md, T9).
        using var idle = new IdleGameSuite();
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(TestBench.Machine, IdleGameSuite.GameLoadName, new ScenarioBaseline(0, 0, 0));
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", IdleGameSuite.Name, "--only", IdleGameSuite.GameLoadName, "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            idle.Scenarios());

        Assert.That(error.ToString(), Is.Empty);
        Assert.Multiple(() =>
        {
            // Zero bytes over every measured tick, which is the goal's promise at this size (goal.md,
            // *Performance*), and the hundred thousand workshops the pass's own pack opened the game at:
            // a pass over a smaller world would say nothing about the budget.
            Assert.That(
                output.ToString(),
                Does.Contain(
                    $"ok      {IdleGameSuite.GameLoadName}: median 0 ns, 99th percentile 0 ns, "
                    + "maximum 0 ns, hitches 0, bytes 0"));
            Assert.That(output.ToString(), Does.Contain("counted workshopsStanding 100000"));

            // The game's own suite and nothing else: a pass of it must not drag the engine's scenarios in.
            Assert.That(output.ToString(), Does.Contain("1 scenario: 1 passed"));

            // The whole report as the message: a pass that failed on one machine and not another says which
            // number it was, without another run to find out.
            Assert.That(exitCode, Is.Zero, output.ToString());
        });
    }

    // 576,000 ticks of a normal game, which is the absence itself: far past the fast tier in a Debug build.
    [Test]
    [Category("Slow")]
    public void Bench_TheCatchUpScenario_RunsEveryTickTheGameMissed_InTheGamesOwnSlicesWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        // A standing clock again, so nothing here is judged on the speed of the machine the tests run on: the
        // budget this scenario proposes is judged by a timing run on the owner's PC (progress.md, T7).
        using var idle = new IdleGameSuite();
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(TestBench.Machine, IdleGameSuite.CatchUpName, new ScenarioBaseline(0, 0, 0));
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", IdleGameSuite.Name, "--only", IdleGameSuite.CatchUpName, "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            idle.Scenarios());

        Assert.That(error.ToString(), Is.Empty);
        Assert.Multiple(() =>
        {
            // Zero bytes over every slice, which is the promise a catch-up is held to as any other tick of
            // the simulation is.
            Assert.That(
                output.ToString(),
                Does.Contain(
                    $"ok      {IdleGameSuite.CatchUpName}: median 0 ns, 99th percentile 0 ns, "
                    + "maximum 0 ns, hitches 0, bytes 0"));

            // The whole absence, run a slice at a time and no tick more: what the scenario is named for.
            Assert.That(output.ToString(), Does.Contain("counted ticksMissed 576000"));
            Assert.That(output.ToString(), Does.Contain("counted ticksRun 576000"));
            Assert.That(output.ToString(), Does.Contain("counted slicesRun 2880"));
            Assert.That(exitCode, Is.Zero, output.ToString());
        });
    }
}

