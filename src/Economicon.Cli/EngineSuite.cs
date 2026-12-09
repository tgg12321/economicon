// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The benchmark scenarios the engine itself brings: the suite <c>engine</c>. A game's and a mod's scenarios
/// are declared the same way and handed to <c>econ bench</c> beside these. The suite keeps what the latest
/// pass of a scenario made, so what really ran can be read after the pass and nothing a pass made outlives it.
/// Public so the tests can run the suite, as <see cref="DiagLoad"/> is.
/// </summary>
public sealed class EngineSuite : IDisposable
{
    /// <summary>The suite's name: the pack part of every scenario name below.</summary>
    public const string Name = "engine";

    // diag-load's M0 definition: 10,000 measured ticks after 100 warm-up ticks, each one a thousand profiler
    // zones, a thousand metric values across a hundred series and a hundred log lines
    // (work/m0-diagnostics/goal.md; work/m1-measurement/questions.md, A9 on why the warm-up stays at 100).
    private const int DiagLoadWarmUpTicks = 100;
    private const int DiagLoadMeasuredTicks = 10_000;

    // The owner's approved M0 budget for diag-load (work/m1-measurement/goal.md, *Performance*).
    private static readonly TickBudget DiagLoadBudget = new(
        Median: TimeSpan.FromMicroseconds(200),
        Percentile99: TimeSpan.FromMicroseconds(400),
        Maximum: TimeSpan.FromMilliseconds(2));

    // Rings that wrap many times over in a pass, as the old benchmark program's do, so every tick costs what
    // a tick of a long run costs (benchmarks/Economicon.Benchmarks/DiagLoadBenchmark.cs).
    private const int RingCapacity = 4_096;

    // fixed-math's definition: a million overflow-checked Fixed64 multiply-and-adds a tick
    // (work/m1-fixed-math/goal.md, *Performance*). An odd count of measured ticks puts the median on the
    // middle tick rather than the lower of two, and 101 is the first odd count whose 99th percentile is not
    // the slowest tick, by the nearest rank the measurement takes percentiles at
    // (ScenarioMeasurement.AtPercent). A tick is milliseconds rather than microseconds, so a longer run would
    // buy a steadier median with seconds of every pass. Five warm-up ticks: the engine compiles a method once
    // and for all on its first call (TieredCompilation is off), so there is no tier to climb out of, only
    // caches to fill.
    private const int FixedMathWarmUpTicks = 5;
    private const int FixedMathMeasuredTicks = 101;

    // The goal's provisional budget was a median of 6.9 ms, the whole frame at 144 fps. Four Release runs on
    // the owner's PC measured medians of 1.322 to 1.341 ms and 99th percentiles to 1.385 ms, and a loaded
    // machine took a 99th percentile to 2.607 ms (work/m1-fixed-math/progress.md, T6), so the median is
    // tightened to 1.9x the slowest median measured and the 99th percentile to 2.5x the worst, which leaves
    // room for the owner's own game beside the run. The slowest tick keeps the frame: a million products may
    // not cost a whole frame, however loaded the machine. A provisional budget may be tightened and never
    // loosened (goal.md, *Performance*).
    private static readonly TickBudget FixedMathBudget = new(
        Median: TimeSpan.FromMilliseconds(2.5),
        Percentile99: TimeSpan.FromMilliseconds(3.5),
        Maximum: TimeSpan.FromMilliseconds(6.9));

    // dmath's definition: 25,000 calls each of Sqrt, Exp, Log and Pow a tick (work/m1-fixed-math/goal.md,
    // *Performance*). The tick counts are fixed-math's and for its reasons: an odd count of measured ticks
    // puts the median on the middle tick, 101 is the first odd count whose 99th percentile is not the slowest
    // tick, and five warm-up ticks fill caches where there is no compilation tier to climb out of.
    private const int DMathWarmUpTicks = 5;
    private const int DMathMeasuredTicks = 101;

    // The goal's provisional budget, set without a measurement, is a median of 6.9 ms - the whole frame at
    // 144 fps - for the 100,000 calls. Eight Release runs on the owner's PC, four of them four at a time,
    // measured medians of 4.252 to 4.435 ms, 99th percentiles to 5.034 ms and a slowest tick of 5.489 ms
    // (work/m1-fixed-math/progress.md, T15). That is 1.56x under the provisional median, where fixed-math's
    // measurement was 5x under its own, so the median stays where the owner set it: the frame. The 99th
    // percentile is held to the same frame, and the slowest tick to two of them, which is the most any frame
    // may cost during play (docs/design, section 9). A provisional budget may be tightened and never
    // loosened (goal.md, *Performance*).
    private static readonly TickBudget DMathBudget = new(
        Median: TimeSpan.FromMilliseconds(6.9),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.8));

    // rng-draws' definition: a million entities, one draw from each one's own stream a tick
    // (work/m1-rng-ids/goal.md, *Performance*). The tick counts are fixed-math's and for its reasons: a tick
    // is milliseconds rather than microseconds, an odd count of measured ticks puts the median on the middle
    // tick, and 101 is the first odd count whose 99th percentile is not the slowest tick.
    private const int RngDrawsWarmUpTicks = 5;
    private const int RngDrawsMeasuredTicks = 101;

    // The goal's provisional budget was a median of 6.9 ms, the whole frame at 144 fps
    // (work/m1-rng-ids/goal.md, *Performance*). Five Release runs of the scenario on the owner's PC measured
    // medians of 2.398 to 2.446 ms, 99th percentiles to 2.524 ms and a slowest tick of 2.593 ms
    // (work/m1-rng-ids/progress.md, T14), so the median is tightened to 1.9x the slowest median measured and
    // the 99th percentile to 2.5x the worst, as fixed-math's budget is, which leaves room for the owner's own
    // game beside the run. The slowest tick keeps the frame: a million draws may not cost a whole frame,
    // however loaded the machine. A provisional budget may be tightened and never loosened (goal.md,
    // *Performance*).
    private static readonly TickBudget RngDrawsBudget = new(
        Median: TimeSpan.FromMilliseconds(4.6),
        Percentile99: TimeSpan.FromMilliseconds(6.3),
        Maximum: TimeSpan.FromMilliseconds(6.9));

    // entity-ids' definition: a thousand allocations and a thousand removals a tick in an allocator holding
    // 100,000 live IDs (work/m1-rng-ids/goal.md, *Performance*). Its tick is microseconds rather than
    // milliseconds, so the tick counts are diag-load's order of magnitude and not fixed-math's: thousands of
    // samples steady a median the clock can barely resolve one tick of, and 10,101 ticks of a few
    // microseconds are a tenth of a second of a pass. An odd measured count puts the median on the middle
    // tick rather than the lower of two.
    private const int EntityIdsWarmUpTicks = 100;
    private const int EntityIdsMeasuredTicks = 10_001;

    // The goal's provisional budget was a median of 100 us, a tenth of the epic's entity-load median, set
    // without a measurement (work/m1-rng-ids/goal.md, *Performance*). Five Release runs of the scenario on
    // the owner's PC measured medians of 7.4 to 7.5 us, 99th percentiles to 12.7 us and worst ticks to
    // 119.3 us (progress.md, T15), so the median is tightened to 1.9x the slowest median measured and the
    // 99th percentile to 2.5x the worst, as fixed-math's and rng-draws' budgets are.
    //
    // The maximum is the one the provisional did not name, and it is not the frame the two millisecond
    // scenarios use: at 7.5 us a tick this scenario's worst tick is the operating system taking the core
    // away and not the work, and the maximum is also what counts a hitch (ScenarioMeasurement), so a
    // maximum the owner's own game trips would report hitches that are nothing of the sort. It is set at
    // 2.5x the worst tick measured, the same multiplier the 99th percentile gets. A provisional budget may
    // be tightened and never loosened (goal.md, *Performance*); the median here is 7x under it.
    private static readonly TickBudget EntityIdsBudget = new(
        Median: TimeSpan.FromMicroseconds(14),
        Percentile99: TimeSpan.FromMicroseconds(32),
        Maximum: TimeSpan.FromMicroseconds(300));

    // schedule-load's definition: the two hundred systems that do nothing of ScheduleLoadModule (goal.md,
    // *Performance*). A tick is tens of microseconds rather than milliseconds, so the tick counts are
    // diag-load's and entity-ids' order of magnitude and not fixed-math's: thousands of samples steady a
    // median the clock can barely resolve one tick of. An odd measured count puts the median on the middle
    // tick rather than the lower of two.
    private const int ScheduleLoadWarmUpTicks = 100;
    private const int ScheduleLoadMeasuredTicks = 10_001;

    // The epic's provisional budget was a median of 50 us, a 99th percentile of 100 us and a slowest tick of
    // 1 ms, set without a measurement (goal.md, *Performance*). Six Release runs on the owner's PC, with
    // other lanes building beside them, measured medians of 11.4 to 11.7 us and 99th percentiles of 13.5 to
    // 13.9 us (work/m1-world-schedule/progress.md, T8), so the median is tightened to 1.9x the slowest
    // median measured and the 99th percentile to 2.5x the worst, the multipliers the other scenarios' budgets
    // use.
    //
    // The slowest tick stays where the epic set it. Those runs' worst ticks were 17.5 to 87.8 us, a spread of
    // five: at 11.5 us a tick the worst of ten thousand is the operating system taking the core away and not
    // the work, and the maximum is also what counts a hitch (ScenarioMeasurement), so a maximum drawn from
    // those numbers would report hitches that are nothing of the sort while the owner's own game runs beside
    // the pass. A provisional budget may be tightened and never loosened (goal.md, *Performance*).
    private static readonly TickBudget ScheduleLoadBudget = new(
        Median: TimeSpan.FromMicroseconds(22),
        Percentile99: TimeSpan.FromMicroseconds(35),
        Maximum: TimeSpan.FromMilliseconds(1));

    private const long WorldId = 1;

    // Nothing in the load draws, so any seed does; a fixed one keeps a pass the same from one run to the next.
    private const ulong Seed = 1;

    // Nothing in the load spawns, so the world holds the fewest IDs an allocator is built with.
    private const int MaximumLiveEntityIds = 1;

    private Profiler? _diagLoadProfiler;
    private MetricSampler? _diagLoadMetrics;
    private World? _diagLoadWorld;
    private Profiler? _scheduleLoadProfiler;
    private MetricSampler? _scheduleLoadMetrics;
    private World? _scheduleLoadWorld;
    private FixedMathLoad? _fixedMath;
    private DMathLoad? _dmath;
    private RngDrawsLoad? _rngDraws;
    private EntityIdsLoad? _entityIds;
    private RulesLoad? _rulesLoad;

    /// <summary>
    /// The ticks the latest pass of <c>diag-load</c> ran, warm-up and measured, counted by the zones each
    /// tick of its world opens; none until it has run.
    /// </summary>
    public long DiagLoadTicksRun => (_diagLoadProfiler?.ZonesClosed ?? 0) / DiagModule.ZonesPerTick;

    /// <summary>
    /// The ticks the latest pass of <c>schedule-load</c> ran, warm-up and measured, counted by the zone its
    /// world opens around each of its systems; none until it has run.
    /// </summary>
    public long ScheduleLoadTicksRun =>
        (_scheduleLoadProfiler?.ZonesClosed ?? 0) / ScheduleLoadModule.Systems;

    /// <summary>
    /// The sum of every product the latest pass of <c>fixed-math</c> accumulated; zero until it has run. A
    /// tick's million products are the pass's whole work, so the sum says which ticks really ran: nothing in
    /// the loop can be dropped while its sum is read here.
    /// </summary>
    public Fixed64 FixedMathAccumulated => _fixedMath?.Accumulated ?? Fixed64.Zero;

    /// <summary>
    /// The raw bits of every result the latest pass of <c>dmath</c> summed; zero until it has run. A tick's
    /// hundred thousand calls are the pass's whole work, so the sum says which ticks really ran: nothing in
    /// the loop can be dropped while its sum is read here.
    /// </summary>
    public long DMathAccumulated => _dmath?.Accumulated ?? 0;

    /// <summary>
    /// The sum of every draw the latest pass of <c>rng-draws</c> folded; zero until it has run. A tick's
    /// million draws are the pass's whole work, so the sum says which ticks really ran: nothing in the loop
    /// can be dropped while its sum is read here.
    /// </summary>
    public ulong RngDrawsAccumulated => _rngDraws?.Accumulated ?? 0;

    /// <summary>
    /// The sum of every ID the latest pass of <c>entity-ids</c> allocated; zero until it has run. A reuse
    /// counter climbs with every churn of its slot, so the sum says which ticks really ran: nothing in the
    /// loop can be dropped while its sum is read here.
    /// </summary>
    public ulong EntityIdsAccumulated => _entityIds?.Accumulated ?? 0;

    /// <summary>
    /// How many entity IDs the latest pass of <c>entity-ids</c> leaves alive; none until it has run. It is
    /// the size the scenario churns at after every tick of the pass, so a pass that ended elsewhere says a
    /// tick cost something another tick did not.
    /// </summary>
    public int EntityIdsLiveCount => _entityIds?.LiveCount ?? 0;

    /// <summary>
    /// The fold of every rule result the latest pass of <c>rules-load</c> evaluated; zero until it has run. A
    /// tick's evaluations are the pass's whole work, so the fold says which ticks really ran: no evaluation
    /// can be dropped while its result is read here.
    /// </summary>
    public ulong RulesLoadAccumulated => _rulesLoad?.Accumulated ?? 0;

    /// <summary>The suite's scenarios, in the order one pass of the suite runs them (questions.md, A8).</summary>
    public BenchmarkScenario[] Scenarios() =>
    [
        new($"{Name}:diag-load", DiagLoadWarmUpTicks, DiagLoadMeasuredTicks, DiagLoadBudget, StartDiagLoad)
        {
            // What each of the load's ten systems took, which the report turns into that system's median,
            // 99th percentile and maximum (goal.md, *Done when*, "Each system's time").
            Systems = () => SystemTimesOf(_diagLoadWorld),
        },
        new($"{Name}:fixed-math", FixedMathWarmUpTicks, FixedMathMeasuredTicks, FixedMathBudget, StartFixedMath)
        {
            // The sum of the pass's products, as the decimal text a Fixed64 prints in: the report then says
            // which ticks really ran, and carries a Fixed64 in the form econ's JSON uses everywhere
            // (work/m1-fixed-math/goal.md, *Done when*, "Visible").
            Produced = () => FixedMathAccumulated.ToString(),
        },
        new($"{Name}:dmath", DMathWarmUpTicks, DMathMeasuredTicks, DMathBudget, StartDMath),
        new($"{Name}:rng-draws", RngDrawsWarmUpTicks, RngDrawsMeasuredTicks, RngDrawsBudget, StartRngDraws)
        {
            // The sum of the pass's draws, as the 16 hex digits this goal writes a fold of random bits in:
            // the report then says which ticks really ran, and carries the one number a reader can compare
            // between two machines without running a test (goal.md, *Agents decide*, on whether a scenario
            // reports extra numbers).
            Produced = () => FormattableString.Invariant($"0x{RngDrawsAccumulated:X16}"),
        },
        new($"{Name}:entity-ids", EntityIdsWarmUpTicks, EntityIdsMeasuredTicks, EntityIdsBudget, StartEntityIds)
        {
            // The sum of the IDs the pass allocated, in the same 16 hex digits: the report then says which
            // ticks really ran (goal.md, *Agents decide*, on whether a scenario reports extra numbers).
            Produced = () => FormattableString.Invariant($"0x{EntityIdsAccumulated:X16}"),
        },
        new($"{Name}:schedule-load", ScheduleLoadWarmUpTicks, ScheduleLoadMeasuredTicks, ScheduleLoadBudget,
            StartScheduleLoad)
        {
            // What each of the two hundred systems took: this scenario is the world's per-system cost and
            // nothing else, so the systems are the whole of what it has to say.
            Systems = () => SystemTimesOf(_scheduleLoadWorld),
        },
        // rules-load's size and budget are written beside its load (RulesLoad), not above with the others'.
        new($"{Name}:rules-load", RulesLoad.WarmUpTicks, RulesLoad.MeasuredTicks, RulesLoad.Budget, StartRulesLoad)
        {
            // The fold of the pass's rule results, in the 16 hex digits the other folds are written in: the
            // report then says which ticks really ran, and carries the one number a reader can compare
            // between two machines, or between a regular and a NativeAOT build, without running a test.
            Produced = () => FormattableString.Invariant($"0x{RulesLoadAccumulated:X16}"),
        },
    ];

    public void Dispose()
    {
        _diagLoadMetrics?.Dispose();
        _scheduleLoadMetrics?.Dispose();
    }

    // What a world scenario's latest pass took per system, and nothing before it has run. Every world
    // scenario answers through this one path, the engine's and a mod's alike (WorldSystemTimes).
    private static ScenarioSystemTimes[] SystemTimesOf(World? world) =>
        world is null ? [] : WorldSystemTimes.Of(world);

    private Action<long> StartDiagLoad(TimeProvider time)
    {
        // The log's lines go to Stream.Null, as the old benchmark program's do: a tick pays for writing each
        // line and for handing a full buffer to the stream, and not for a disk (DiagLoadBenchmark).
        var profiler = new Profiler(time, RingCapacity);
        var metrics = new MetricSampler(RingCapacity);

        // A world of the engine's diag module alone: the pass's ticks are its ticks, so they carry everything
        // a tick of a world costs - the log context, the per-system timing and the tick's metric sample.
        // It keeps the measured ticks' times, so once the warm-up has rolled through the ring holds exactly
        // the ticks the report judges.
        var world = new WorldBuilder([new DiagModule()])
        {
            Seed = new WorldSeed(Seed),
            Time = time,
            Log = new JsonLinesLog(Stream.Null, WorldId, LogLevel.Information),
            Metrics = metrics,
            Profiler = profiler,
            MaximumLiveEntityIds = MaximumLiveEntityIds,
            TimedTickCapacity = DiagLoadMeasuredTicks,
        }.Build();

        // A pass of its own for every start. Nothing starts a suite twice today — the verb makes a new one
        // for each run — but the runtime holds a sampler's meters until it is disposed, so a second start
        // disposes the pass before it and the last pass goes on dispose.
        _diagLoadMetrics?.Dispose();
        _diagLoadProfiler = profiler;
        _diagLoadMetrics = metrics;
        _diagLoadWorld = world;

        // The world numbers its own ticks from 0, as the pass does, so the tick it is handed is its own.
        return _ => world.Advance();
    }

    // A world of the engine's schedule-load module alone: two hundred systems that do nothing, so the pass
    // measures what the world costs per system - the log context, a zone, a clock reading and the tick's
    // metric sample - and nothing of a system's own work. It keeps the measured ticks' times, as diag-load's
    // does, so once the warm-up has rolled through the ring holds exactly the ticks the report judges.
    private Action<long> StartScheduleLoad(TimeProvider time)
    {
        var profiler = new Profiler(time, RingCapacity);
        var metrics = new MetricSampler(RingCapacity);
        var world = new WorldBuilder([new ScheduleLoadModule()])
        {
            Seed = new WorldSeed(Seed),
            Time = time,
            Log = new JsonLinesLog(Stream.Null, WorldId, LogLevel.Information),
            Metrics = metrics,
            Profiler = profiler,
            MaximumLiveEntityIds = MaximumLiveEntityIds,
            TimedTickCapacity = ScheduleLoadMeasuredTicks,
        }.Build();

        // A pass of its own for every start, as diag-load has: the sampler holds its meters until it is
        // disposed, so the pass before this one goes now and the last one goes on dispose.
        _scheduleLoadMetrics?.Dispose();
        _scheduleLoadProfiler = profiler;
        _scheduleLoadMetrics = metrics;
        _scheduleLoadWorld = world;

        return _ => world.Advance();
    }

    // A pass of its own for every start, as diag-load has: the sum read after a pass is that pass's alone.
    // The loop reads no clock, so the host's is not passed on.
    private Action<long> StartFixedMath(TimeProvider time)
    {
        var load = new FixedMathLoad();
        _fixedMath = load;

        return load.RunTick;
    }

    // A pass of its own for every start, as the two above have, and no clock read in the loop either.
    private Action<long> StartDMath(TimeProvider time)
    {
        var load = new DMathLoad();
        _dmath = load;

        return load.RunTick;
    }

    // A pass of its own for every start, as the three above have. The start is where the pass's million
    // entity IDs are made, so a tick draws and does nothing else.
    private Action<long> StartRngDraws(TimeProvider time)
    {
        var load = new RngDrawsLoad();
        _rngDraws = load;

        return load.RunTick;
    }

    // A pass of its own for every start, as the four above have: the world a pass churns is filled in its
    // own start, so the first tick of a pass costs what the last one did. The tick takes no tick number -
    // the allocator's state is what moves a tick on - so the start wraps it once here rather than a tick
    // paying for anything.
    private Action<long> StartEntityIds(TimeProvider time)
    {
        var load = new EntityIdsLoad();
        _entityIds = load;

        return _ => load.RunTick();
    }

    // A pass of its own for every start, as the loads above have. The start is where the pass's table is
    // drawn and its two rules are compiled, so a tick evaluates and does nothing else.
    private Action<long> StartRulesLoad(TimeProvider time)
    {
        var load = new RulesLoad();
        _rulesLoad = load;

        return load.RunTick;
    }
}
