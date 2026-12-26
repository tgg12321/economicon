// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The tick scenario of the idle game's own benchmark suite, <c>econ bench idle</c>: a tick of the whole game
/// over the hundred thousand workshops the goal measures a tick at (work/m7-idle-rules/goal.md,
/// *Performance*). A suite of its own, as the rendering one is, because a game's scenarios are not the
/// engine's: a pass of <c>engine</c> must not spend minutes on a game's world. The suite's drawn rows need a
/// GPU device and are run from <c>Economicon.Cli.Rendering.Tests</c>, so every pass here names the tick row
/// alone (<c>IdleFrameLoadTests</c>).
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

        var scenario = idle.Scenarios()[0];

        Assert.Multiple(() =>
        {
            // First of the suite, because it needs no window where every row after it owns SDL for its pass.
            Assert.That(scenario.Name, Is.EqualTo("idle:game-load"));
            Assert.That(scenario.WarmUpTicks, Is.EqualTo(100));
            Assert.That(scenario.MeasuredTicks, Is.EqualTo(1_001));

            // A tick of a simulation allocates nothing, and this one is held to that with no allowance.
            Assert.That(scenario.MayAllocate, Is.False);
            Assert.That(scenario.BytesAllowedPerTick, Is.Zero);
        });
    }

    /// <summary>
    /// The suite declares a drawn row for every screen of the game's pack, one for the game saving itself and
    /// one for the catch-up, in that order and after the tick: a row left out of the list is a measurement
    /// nobody takes, and a drawn row that ran before the tick would own SDL while the tick wanted none of it.
    /// </summary>
    [Test]
    public void Scenarios_TheIdleGamesSuite_HoldADrawnRowForEveryScreenTheSavingAndTheCatchUp()
    {
        using var idle = new IdleGameSuite();

        var names = idle.Scenarios().Select(scenario => scenario.Name);

        Assert.That(
            names,
            Is.EqualTo(
                new[] { IdleGameSuite.GameLoadName }
                    .Concat(IdleGameSuite.Screens.Select(IdleGameSuite.FrameRowOf))
                    .Concat([IdleGameSuite.SavingName, IdleGameSuite.CatchUpName])));
    }

    /// <summary>
    /// Every drawn row of a frame is judged against the numbers the goal states - a 99th percentile at or
    /// under the 6.9 ms frame a game at 144 fps has and no frame over 13.9 ms - and holds its frame thread to
    /// no byte at all, while the catch-up alone is measured with nothing judging it, which is what the goal
    /// asks for so the epic can set its budget from the number (work/m7-idle-game/plan.json, T10). A row
    /// whose budget was loosened, or whose bytes went unjudged, would pass a game that hitches.
    /// </summary>
    [Test]
    public void Scenarios_OfTheIdleGamesDrawnRows_AreJudgedAgainstTheGoalsFrameTimesAndNoByte()
    {
        using var idle = new IdleGameSuite();
        var rows = idle.Scenarios().ToDictionary(scenario => scenario.Name, StringComparer.Ordinal);

        Assert.Multiple(() =>
        {
            foreach (var name in IdleGameSuite.Screens.Select(IdleGameSuite.FrameRowOf).Append(IdleGameSuite.SavingName))
            {
                Assert.That(rows[name].Budget.Percentile99, Is.EqualTo(TimeSpan.FromMilliseconds(6.9)), name);
                Assert.That(rows[name].Budget.Maximum, Is.EqualTo(TimeSpan.FromMilliseconds(13.9)), name);
                Assert.That(rows[name].MayAllocate, Is.False, name);
                Assert.That(rows[name].BytesAllowedPerTick, Is.Zero, name);
            }

            Assert.That(rows[IdleGameSuite.CatchUpName].Budget.Maximum, Is.EqualTo(TimeSpan.MaxValue));
            Assert.That(rows[IdleGameSuite.CatchUpName].MayAllocate, Is.False);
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

            // The row this pass named and nothing else: a pass of the game's suite must not drag the
            // engine's scenarios in, and a tick measured here must not drag the suite's drawn rows in.
            Assert.That(output.ToString(), Does.Contain("1 scenario: 1 passed"));

            // The whole report as the message: a pass that failed on one machine and not another says which
            // number it was, without another run to find out.
            Assert.That(exitCode, Is.Zero, output.ToString());
        });
    }
}
