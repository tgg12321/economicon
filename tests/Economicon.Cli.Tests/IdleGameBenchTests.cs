// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The idle game's own benchmark suite, <c>econ bench idle</c>: a tick of the whole game over the hundred
/// thousand workshops the goal measures a tick at (work/m7-idle-rules/goal.md, *Performance*), and eight
/// hours of time away caught up in a normal game through the game's own bounded slices. A suite of its own,
/// as the rendering one is, because a game's scenarios are not the engine's: a pass of <c>engine</c> must not
/// spend minutes on a game's world. The suite's drawn rows need a GPU device and are run from
/// <c>Economicon.Cli.Rendering.Tests</c> (<c>IdleFrameLoadTests</c>).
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

    [Test]
    public void Scenarios_TheIdleGamesSuite_HoldEightHoursOfTimeAwayInTheGamesOwnSlices()
    {
        using var idle = new IdleGameSuite();

        var scenario = idle.Scenarios()[1];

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

    /// <summary>
    /// The suite declares a drawn row for every screen of the game's pack, one for the game saving itself and
    /// one for the catch-up, in that order and after the tick: a row left out of the list is a measurement
    /// nobody takes, and a drawn row that ran before the ticks would own SDL while the tick wanted none of it.
    /// </summary>
    [Test]
    public void Scenarios_TheIdleGamesSuite_HoldADrawnRowForEveryScreenTheSavingAndTheCatchUp()
    {
        using var idle = new IdleGameSuite();

        var names = idle.Scenarios().Select(scenario => scenario.Name);

        Assert.That(
            names,
            Is.EqualTo(
                new[] { IdleGameSuite.GameLoadName, IdleGameSuite.CatchUpName, IdleGameSuite.GameFrameName }
                    .Concat(IdleGameSuite.Screens.Select(IdleGameSuite.FrameRowOf))
                    .Concat([IdleGameSuite.SavingName, IdleGameSuite.CatchUpFramesName])));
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

            Assert.That(rows[IdleGameSuite.CatchUpFramesName].Budget.Maximum, Is.EqualTo(TimeSpan.MaxValue));
            Assert.That(rows[IdleGameSuite.CatchUpFramesName].MayAllocate, Is.False);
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

    /// <summary>
    /// The game's own drawn scene: the real screens of a normal game of a thousand workshops, drawn at the
    /// size design section 9 states its frame budget at and judged against that budget. Nothing runs here -
    /// no window, no GPU device, no world - which is what lets this test stand beside the two above in the
    /// fast tier; the pass that draws is IdleGameFrameScenarioTests.
    /// </summary>
    [Test]
    public void Scenarios_TheIdleGamesSuite_DrawTheRealScreensOfANormalGameAt1440p()
    {
        using var idle = new IdleGameSuite();

        var scenario = idle.Scenarios()[2];

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Name, Is.EqualTo("idle:game-frame"));

            // The frame the budget is a promise about: 2560x1440 over the thousand workshops the epic calls
            // a normal game (work/m7-sample-game/goal.md, *Performance*).
            Assert.That(IdleGameFrameLoad.Width, Is.EqualTo(2560));
            Assert.That(IdleGameFrameLoad.Height, Is.EqualTo(1440));
            Assert.That(IdleGameCrowd.ANormalGame.Workshops, Is.EqualTo(1_000));

            // The 10,000 measured frames the epic asks of every drawn scene, rounded up to a whole power of
            // two, after the warm-up the engine's own drawn scenes take.
            Assert.That(scenario.WarmUpTicks, Is.EqualTo(512));
            Assert.That(scenario.MeasuredTicks, Is.GreaterThanOrEqualTo(10_000));

            // Design section 9's frame: 144 frames a second is 6.9 ms, and no frame may take over twice it.
            Assert.That(scenario.Budget.Percentile99, Is.EqualTo(TimeSpan.FromMilliseconds(6.9)));
            Assert.That(scenario.Budget.Maximum, Is.EqualTo(TimeSpan.FromMilliseconds(13.9)));

            // A frame of a game allocates nothing in steady state, with no allowance.
            Assert.That(scenario.MayAllocate, Is.False);
            Assert.That(scenario.BytesAllowedPerTick, Is.Zero);

            // The backend, the size and the queue depth decide what a frame costs and none of them is in the
            // name, so the baseline is stored under the shape the frames really ran at.
            Assert.That((object?)scenario.MeasuredUnder, Is.Not.Null);
            Assert.That((object?)scenario.Faults, Is.Not.Null);
        });
    }

    /// <summary>
    /// The seam a mod's screens and a game in a repository of its own reach this scenario by: the scene is
    /// composed out of the engine's public host, renderer, content and interface API and the game's own two
    /// sides, and out of no internal of the engine's. The game's screens come from its presentation assembly
    /// through its public types alone, which is the same surface a mod's screens are built on, so a game
    /// elsewhere declares a scene of its own exactly this way and hands it to <c>econ bench</c>
    /// (Program.Run with scenarios of the caller's).
    /// </summary>
    [Test]
    public void TheDrawnScene_EveryEngineTypeItIsComposedFrom_IsPublicApiAModWouldReach()
    {
        var engineTypes = typeof(IdleGameFrameLoad)
            .GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .SelectMany(constructor => constructor.GetParameters().Select(parameter => parameter.ParameterType))
            .Concat(typeof(IdleGameFrameLoad)
                .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                .Select(field => field.FieldType))
            .Select(type => Nullable.GetUnderlyingType(type) ?? type)
            .Where(type => type.Assembly != typeof(IdleGameFrameLoad).Assembly)
            .Distinct()
            .ToList();

        Assert.That(engineTypes, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(
                engineTypes.Where(type => !type.IsPublic && !type.IsNestedPublic),
                Is.Empty,
                "the drawn scene reaches a type a mod could not");

            // The game's own screens and yard, from the assembly a game in its own repository would write.
            Assert.That(
                engineTypes.Select(type => type.Assembly.GetName().Name),
                Has.Member("IdleGame.Presentation"));
        });
    }
}
