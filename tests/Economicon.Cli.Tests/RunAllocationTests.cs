// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a run adds to a tick: the tick's own time and each system's into buckets, every metric series into
/// three numbers, and a checkpoint's hash into the report as it goes. None of it may allocate, or a run of
/// any length would collect garbage mid-tick and the report would be the hitch it is there to find.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class RunAllocationTests
{
    // Every tick a checkpoint, which is the most a run can ask of itself: the hash of the world's state is
    // taken and one trail entry is written into the report on every single tick.
    private const string DiagLoadHashedEveryTick = """
        {
          "formatVersion": 2,
          "name": "test:diag-load",
          "modules": [{ "id": "diag:load", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 1000,
          "settings": { "checkpointInterval": 1 }
        }
        """;

    // A claim about every single tick, half of them about the world hash and half about a field of the
    // stand-in mod's stockroom: the most judging a run can be asked to do per tick.
    private const int TicksClaimed = 500;

    // Over the 13,900 microsecond hitch budget the scenario below leaves at its default: every tick of the
    // run is a hitch, and the limit is above the ticks the measurement runs, so every one is captured whole.
    private const long OverTheBudgetMicroseconds = 20_000;

    private const string EveryTickOverTheHitchBudget = """
        {
          "formatVersion": 2,
          "name": "test:every-tick-a-hitch",
          "modules": [{ "id": "slowmod:mod", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 1000,
          "settings": { "checkpointInterval": 1, "hitchLimit": 1000 }
        }
        """;

    [Test]
    public void AdvanceTick_AfterWarmUp_AllocatesNothingOnTheThreadThatRunsTheTick()
    {
        using var runs = RunsFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var scenario = ScenarioFile.ReadFrom(scenarios.Write(DiagLoadHashedEveryTick));
        // The one thread that calls it: no system of the load splits its work, and a pool of the machine's
        // cores would have the measurement contending for threads nothing uses.
        using var jobs = new JobScheduler(threadCount: 1);
        using var run = ScenarioRun.Start(
            scenario, ModuleCatalog.OfTheEngine.Build(scenario), RunFolder.New(runs.Path, TimeProvider.System),
            TimeProvider.System, jobs, writesTrace: false, capturesHitches: false);

        var bytes = Allocation.Measure(warmUpRuns: 100, measuredRuns: 400, _ => run.AdvanceTick());

        run.Finish();
        Assert.That(bytes, Is.Zero);
    }

    // Judging is resolved before the first tick, so answering a claim reads one field or takes one hash: a
    // scenario that claims something of every tick may not allocate on any of them.
    [Test]
    public void AdvanceTick_WithAClaimOnEveryTick_AllocatesNothingOnTheThreadThatRunsTheTick()
    {
        using var runs = RunsFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var scenario = ScenarioFile.ReadFrom(scenarios.Write(TheStockroomClaimedEveryTick()));
        var catalog = new ModuleCatalog(() => new TestMod.StockroomModule());
        using var jobs = new JobScheduler(threadCount: 1);
        using var run = ScenarioRun.Start(
            scenario, catalog.Build(scenario), RunFolder.New(runs.Path, TimeProvider.System), TimeProvider.System,
            jobs, writesTrace: false, capturesHitches: false);

        var bytes = Allocation.Measure(warmUpRuns: 100, measuredRuns: 400, _ => run.AdvanceTick());

        run.Finish();
        Assert.That(bytes, Is.Zero);
    }

    /// <summary>
    /// The same with the report recording and hitch capture on, every tick a hitch: the zones of the tick
    /// are read off the profiler's rings and written onto the hitches' own file as the tick closes, and a
    /// tick that captures itself may allocate no more than one that does not (goal.md, Hitch capture).
    /// </summary>
    [Test]
    public void AdvanceTick_WithEveryTickCapturedAsAHitch_AllocatesNothingOnTheThreadThatRunsTheTick()
    {
        using var runs = RunsFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero));
        var scenario = ScenarioFile.ReadFrom(scenarios.Write(EveryTickOverTheHitchBudget));
        var catalog = new ModuleCatalog(() => new SlowTickModule(clock, OverTheBudgetMicroseconds));
        using var jobs = new JobScheduler(threadCount: 1);
        using var run = ScenarioRun.Start(
            scenario, catalog.Build(scenario), RunFolder.New(runs.Path, clock), clock, jobs,
            writesTrace: false, capturesHitches: true);

        var bytes = Allocation.Measure(warmUpRuns: 100, measuredRuns: 400, _ => run.AdvanceTick());

        run.Finish();
        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);
            Assert.That(run.TicksRun, Is.EqualTo(500));
        });
    }

    // The same for a claim about one entity's component: the entity is looked up and its field read as the
    // tick closes, and a run that claims something of every tick may not allocate on any of them. The
    // entity the claims name is on the mod's bench for its first ticks and taken off it later, so both the
    // reading and the looking for an entity that is gone are measured.
    [Test]
    public void AdvanceTick_WithAClaimOnAnEntitysComponentEveryTick_AllocatesNothingOnTheThreadThatRunsTheTick()
    {
        using var runs = RunsFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var scenario = ScenarioFile.ReadFrom(scenarios.Write(TheBenchClaimedEveryTick()));
        var catalog = new ModuleCatalog(() => new TestMod.OrdersModule());
        using var jobs = new JobScheduler(threadCount: 1);
        using var run = ScenarioRun.Start(
            scenario, catalog.Build(scenario), RunFolder.New(runs.Path, TimeProvider.System), TimeProvider.System,
            jobs, writesTrace: false, capturesHitches: false);

        var bytes = Allocation.Measure(warmUpRuns: 100, measuredRuns: 400, _ => run.AdvanceTick());

        run.Finish();
        Assert.That(bytes, Is.Zero);
    }

    private static string TheBenchClaimedEveryTick()
    {
        var claims = Enumerable.Range(0, TicksClaimed)
            .Select(tick => $$"""{ "select": "testmod:order/0#1/0", "expected": 1, "tick": {{tick}} }""");
        return $$"""
            {
              "formatVersion": 2,
              "name": "test:bench-claimed",
              "modules": [{ "id": "testmod:workbench", "version": "1.0.0" }],
              "seed": 7,
              "ticks": 1000,
              "settings": { "checkpointInterval": 1, "maximumEntities": 64 },
              "assertions": [{{string.Join(",", claims)}}]
            }
            """;
    }

    private static string TheStockroomClaimedEveryTick()
    {
        var claims = Enumerable.Range(0, TicksClaimed).Select(tick => tick % 2 == 0
            ? $$"""{ "select": "testmod:stock/0/0", "expected": 0, "tick": {{tick}} }"""
            : $$"""{ "hash": "0000000000000000", "tick": {{tick}} }""");
        return $$"""
            {
              "formatVersion": 2,
              "name": "test:stock-claimed",
              "modules": [{ "id": "testmod:stockroom", "version": "1.0.0" }],
              "seed": 7,
              "ticks": 1000,
              "settings": { "checkpointInterval": 1 },
              "assertions": [{{string.Join(",", claims)}}]
            }
            """;
    }
}
