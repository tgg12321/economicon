// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The suite's watch pair: core-load's world with the store-access checks on, once with nobody watching and
/// once with one watch on a field a system rewrites every tick (goal.md, *Performance*). Apart from
/// <c>EngineSuiteTests</c>, which holds the rest of the suite's, so neither file outgrows the length the
/// guard scan allows.
/// </summary>
public class EngineSuiteWatchLoadTests
{
    private const string WatchLoad = EngineSuite.WatchLoadName;
    private const string WatchLoadNoWatch = EngineSuite.WatchLoadNoWatchName;

    // core-load's own sizes, which the pair runs at, read here so a change to either shows.
    private const int WarmUpTicks = 300;
    private const int MeasuredTicks = 1_001;

    // What the goal allows one watch: 5 per cent of the median of the same world nobody watches.
    private const int FivePerCent = 5;

    // The report's names for what a pass of the pair's watches saw.
    private const string WatchedChangeCount = "watchedChangeCount";
    private const string WatchedChangesLogged = "watchedChangesLogged";
    private const string LiveEntityCount = "liveEntityCount";

    [Test]
    public void Scenarios_TheWatchPair_RunCoreLoadsTicksAndHoldTheWatchToFivePerCentOfTheUnwatchedMedian()
    {
        using var engine = new EngineSuite();
        var scenarios = engine.Scenarios();

        var watched = Named(scenarios, WatchLoad);
        var unwatched = Named(scenarios, WatchLoadNoWatch);

        Assert.Multiple(() =>
        {
            // The same world over the same ticks, so the difference between the two medians is the watch and
            // nothing else.
            Assert.That((watched.WarmUpTicks, watched.MeasuredTicks), Is.EqualTo((WarmUpTicks, MeasuredTicks)));
            Assert.That(
                (unwatched.WarmUpTicks, unwatched.MeasuredTicks),
                Is.EqualTo((watched.WarmUpTicks, watched.MeasuredTicks)));

            // core-load's own tick budget: the pair runs core-load's world, and the checks and the watch may
            // not push its tick past what a tick of that world may cost.
            Assert.That(watched.Budget, Is.EqualTo(Named(scenarios, EngineSuite.CoreLoadName).Budget));
            Assert.That(unwatched.Budget, Is.EqualTo(watched.Budget));

            // The goal's 5 per cent, as what the watched pass's median may add over the unwatched one's.
            Assert.That(
                watched.AddedCostLimit,
                Is.EqualTo(new AddedCostLimit(WatchLoadNoWatch, PercentOfItsMedian: FivePerCent)));
            Assert.That(unwatched.AddedCostLimit, Is.Null);

            // Neither may allocate a byte: a watched tick allocates nothing either
            // (Economicon.Sim.Tests/WatchAllocationTests.cs).
            Assert.That(watched.BytesAllowedPerTick, Is.Zero);
            Assert.That(watched.MayAllocate, Is.False);
            Assert.That(unwatched.MayAllocate, Is.False);
        });
    }

    [Test]
    public void WatchLoadChecksStoreAccess_BeforeAPassHasRun_IsNothing()
    {
        using var engine = new EngineSuite();

        Assert.That(engine.WatchLoadChecksStoreAccess, Is.Null);
    }

    // One real pass of the pair, which is how the allowance is read and the only way the numbers the goal
    // asks for can be seen: the watched pass logs one change a tick, the unwatched one none, both worlds
    // check store access, and neither allocated a byte on the tick's thread. Slow: two full-size worlds of
    // 1,401 ticks each with the checks on.
    [Test]
    [Category("Slow")]
    public void BenchJson_TheWatchPair_LogsOneChangeATickWatchedAndNoneUnwatchedWithTheChecksOn()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, WatchLoadNoWatch, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, WatchLoad, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var scenarios = engine.Scenarios();

        var exit = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(scenarios, WatchLoadNoWatch), Named(scenarios, WatchLoad)]);

        Assert.That(error.ToString(), Is.Empty);
        using var report = JsonDocument.Parse(output.ToString());
        var unwatched = report.RootElement.GetProperty("scenarios")[0];
        var watched = report.RootElement.GetProperty("scenarios")[1];

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.Zero);
            Assert.That(watched.GetProperty("scenario").GetString(), Is.EqualTo(WatchLoad));
            Assert.That(unwatched.GetProperty("scenario").GetString(), Is.EqualTo(WatchLoadNoWatch));

            // One change a tick, over the warm-up and the measured ticks both: the field the watch names is
            // rewritten by the fold every tick. The ring holds the latest of them and counts them all.
            Assert.That(
                CountOf(watched, WatchedChangesLogged), Is.EqualTo(WarmUpTicks + MeasuredTicks));

            // The ring holds the latest of them and dropped the rest, which is what keeps a watch on a
            // scenario's world from growing with its ticks.
            Assert.That(CountOf(watched, WatchedChangeCount), Is.Positive);
            Assert.That(
                CountOf(watched, WatchedChangeCount),
                Is.LessThan(CountOf(watched, WatchedChangesLogged)));

            // Nobody watching the other pass, which is what makes the pair a measurement of the watch.
            Assert.That(CountOf(unwatched, WatchedChangesLogged), Is.Zero);
            Assert.That(CountOf(unwatched, WatchedChangeCount), Is.Zero);

            // What the watch cost, read against the pass before it in the same run.
            Assert.That(
                watched.GetProperty("addedCost").GetProperty("overScenario").GetString(),
                Is.EqualTo(WatchLoadNoWatch));
            Assert.That(
                unwatched.GetProperty("addedCost").ValueKind, Is.EqualTo(JsonValueKind.Null));

            // The checks the goal asks the pair to run with, and the world at the size it churns at.
            Assert.That(engine.WatchLoadChecksStoreAccess, Is.True);
            Assert.That(CountOf(watched, LiveEntityCount), Is.EqualTo(CoreLoadModule.ScenarioEntities));

            // Nothing allocated over the measured ticks, with the checks on and a watch set.
            Assert.That(watched.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
            Assert.That(unwatched.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
        });
    }

    private static long CountOf(JsonElement scenario, string count) =>
        scenario.GetProperty("counts").GetProperty(count).GetInt64();

    private static BenchmarkScenario Named(BenchmarkScenario[] scenarios, string name) =>
        scenarios.Single(scenario => string.Equals(scenario.Name, name, StringComparison.Ordinal));
}
