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
public sealed partial class EngineSuite : IDisposable
{
    /// <summary>The suite's name: the pack part of every scenario name below.</summary>
    public const string Name = "engine";

    // Rings that wrap many times over in a pass, as the old benchmark program's do, so every tick costs what
    // a tick of a long run costs (benchmarks/Economicon.Benchmarks/DiagLoadBenchmark.cs).
    private const int RingCapacity = 4_096;

    // The report's name for the one number hash-load counts.
    private const string HashLoadUnwrittenStoreHashCountName = "unwrittenStoreHashCount";

    private const long WorldId = 1;

    // Nothing in the load draws, so any seed does; a fixed one keeps a pass the same from one run to the next.
    private const ulong Seed = 1;

    // Nothing in the load spawns, so the world holds the fewest IDs an allocator is built with.
    private const int MaximumLiveEntityIds = 1;

    // A pass measures the tick players get, and a budget is a promise about that tick: every world the suite
    // builds leaves out the check on which stores a system touches, which a test's and a development run's
    // world has on (work/m1-table-stores-hashing/progress.md, T6).
    private const bool ChecksStoreAccess = false;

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
    private HashLoad? _hashLoad;
    private FieldImageLoad? _fieldImage;
    private SerializeLoad? _serializeLoad;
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
    /// Whether the world of the latest pass of <c>diag-load</c> checks its systems' store access; nothing
    /// until it has started. It does not: a pass measures the tick players get.
    /// </summary>
    public bool? DiagLoadChecksStoreAccess => _diagLoadWorld?.ChecksStoreAccess;

    /// <summary>
    /// Whether the world of the latest pass of <c>schedule-load</c> checks its systems' store access;
    /// nothing until it has started. It does not, as <c>diag-load</c>'s does not.
    /// </summary>
    public bool? ScheduleLoadChecksStoreAccess => _scheduleLoadWorld?.ChecksStoreAccess;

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
    /// The hash the latest pass of <c>hash-load</c> left after its last tick; zero until it has run. A tick's
    /// number is in every value it writes, so the hash says which ticks really ran.
    /// </summary>
    public ulong HashLoadLastHash => _hashLoad?.LastHash ?? 0;

    /// <summary>
    /// How many times the ticks of the latest pass of <c>hash-load</c> hashed the store no tick writes; zero
    /// until it has run, and zero after it too: a store nothing wrote since its last hash is not hashed again.
    /// </summary>
    public long HashLoadUnwrittenStoreHashCount => _hashLoad?.UnwrittenStoreHashCount ?? 0;

    /// <summary>
    /// The bytes every tick of the latest pass of <c>field-image</c> wrote, one picture a tick; zero until it
    /// has run. A tick's whole work ends in those bytes, so the count says which ticks really ran: a pass
    /// that skipped a tick or ran one twice reaches another number.
    /// </summary>
    public long FieldImageBytesWritten => _fieldImage?.BytesWritten ?? 0;

    /// <summary>
    /// How many records the latest pass of <c>serialize-load</c> read back as they were written; none until
    /// it has run. A tick throws on the first record that is not, so the count says which ticks really ran
    /// and that every read of every one of them was checked.
    /// </summary>
    public long SerializeLoadRecordsReadBack => _serializeLoad?.RecordsReadBack ?? 0;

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
            StateHashes = () => StateHashesOf(_diagLoadWorld),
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
            StateHashes = () => StateHashesOf(_scheduleLoadWorld),
        },
        HashLoadScenario(),
        FieldImageScenario(),
        SerializeLoadScenario(),
        PackOrderScenario(),
        RulesLoadScenario(),
    ];

    public void Dispose()
    {
        _diagLoadMetrics?.Dispose();
        _scheduleLoadMetrics?.Dispose();
        _fieldImage?.Dispose();
    }

    // The newest scenarios are each made by a method of their own: written in place, the nine of them took
    // Scenarios() past the length the build allows, and the next one added there costs one line.
    private BenchmarkScenario HashLoadScenario() =>
        new($"{Name}:hash-load", HashLoadWarmUpTicks, HashLoadMeasuredTicks, HashLoadBudget, StartHashLoad)
        {
            // The last tick's hash, in the same 16 hex digits: the report then says which ticks really ran,
            // and carries the one number a reader can compare between two machines
            // (work/m1-table-stores-hashing/goal.md, *Done when*, item 4).
            Produced = () => FormattableString.Invariant($"0x{HashLoadLastHash:X16}"),

            // How many times the pass's ticks hashed the store no tick writes, a number in a field of its
            // own: 0 says a large store that did not change cost the pass nothing (goal.md, item 4).
            Counts = HashLoadCounts,
        };

    private BenchmarkScenario FieldImageScenario() =>
        new($"{Name}:field-image", FieldImageWarmUpTicks, FieldImageMeasuredTicks, FieldImageBudget,
            StartFieldImage)
        {
            BytesAllowedPerTick = FieldImageBytesAllowedPerTick,

            // The bytes the pass wrote, which is one picture a tick: the report then says which ticks really
            // ran, and a reader sees how large the picture this scenario makes is (work/m2-field-images/goal.md,
            // *Agents decide*, on whether a scenario reports extra numbers).
            Produced = () => FormattableString.Invariant($"{FieldImageBytesWritten} bytes"),
        };

    private BenchmarkScenario SerializeLoadScenario() =>
        new(
            $"{Name}:serialize-load", SerializeLoadWarmUpTicks, SerializeLoadMeasuredTicks, SerializeLoadBudget,
            StartSerializeLoad)
        {
            // The records the pass read back as they were written, a thousand a tick: the report then says
            // which ticks really ran (work/m2-binary-format/goal.md, *Agents decide*, on whether a scenario
            // reports extra numbers).
            Produced = () => FormattableString.Invariant($"{SerializeLoadRecordsReadBack}"),
        };

    // rules-load's size and budget are written beside its load (RulesLoad), not above with the others'.
    private BenchmarkScenario RulesLoadScenario() =>
        new($"{Name}:rules-load", RulesLoad.WarmUpTicks, RulesLoad.MeasuredTicks, RulesLoad.Budget, StartRulesLoad)
        {
            // The fold of the pass's rule results, in the 16 hex digits the other folds are written in: the
            // report then says which ticks really ran, and carries the one number a reader can compare
            // between two machines, or between a regular and a NativeAOT build, without running a test.
            Produced = () => FormattableString.Invariant($"0x{RulesLoadAccumulated:X16}"),
        };

    // What a world scenario's latest pass took per system, and nothing before it has run. Every world
    // scenario answers through this one path, the engine's and a mod's alike (WorldSystemTimes).
    private static ScenarioSystemTimes[] SystemTimesOf(World? world) =>
        world is null ? [] : WorldSystemTimes.Of(world);

    // What a world scenario's latest pass left its world's state at, which every scenario that runs a world
    // says (work/m1-table-stores-hashing/goal.md, *Done when*, item 6), through the one path they all answer
    // by (WorldStateHashes). A report reads it after a pass; before one there is no world.
    private static ScenarioStateHashes StateHashesOf(World? world) =>
        WorldStateHashes.Of(
            world ?? throw new InvalidOperationException("The scenario has not run, so its world has no hashes."));

    // Out of Scenarios() so the list of scenarios stays one screen: with schedule-load and hash-load both in
    // it, the dictionary written in place took the method past the length the build allows.
    private Dictionary<string, long> HashLoadCounts() =>
        new(StringComparer.Ordinal) { [HashLoadUnwrittenStoreHashCountName] = HashLoadUnwrittenStoreHashCount };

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
            ChecksStoreAccess = ChecksStoreAccess,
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
            ChecksStoreAccess = ChecksStoreAccess,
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

    // A pass of its own for every start, as the five above have: the two 32 MB table stores of a pass are
    // made in its own start, so a tick writes and hashes and does nothing else.
    private Action<long> StartHashLoad(TimeProvider time)
    {
        var load = new HashLoad();
        _hashLoad = load;

        return load.RunTick;
    }

    // A pass of its own for every start, as the six above have: the grid, the buffers and the file are made
    // here, so a tick draws and writes and nothing else. The pass before it is disposed, because each holds
    // a file open; the last pass goes on dispose. The tick takes no tick number - every tick draws the same
    // grid, which is the scenario's work - so the start wraps it once here rather than a tick paying for
    // anything.
    private Action<long> StartFieldImage(TimeProvider time)
    {
        var load = new FieldImageLoad();
        _fieldImage?.Dispose();
        _fieldImage = load;

        return _ => load.RunTick();
    }

    // A pass of its own for every start, as the seven above have: the records and the buffer a pass writes
    // into are made in its own start, and the count read after a pass is that pass's alone.
    private Action<long> StartSerializeLoad(TimeProvider time)
    {
        var load = new SerializeLoad();
        _serializeLoad = load;

        return load.RunTick;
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
