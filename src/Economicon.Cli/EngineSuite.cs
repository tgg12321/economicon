// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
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

    // The other switch a development run turns on and a release run does not: hashing every store on a tick
    // no checkpoint falls on. Every world the suite builds checkpoints every tick, so this changes none of
    // the hashes a pass compares, only the cadence it measures (work/m2-replays/goal.md, *Done when*).
    private const bool HashesEveryStoreEveryTick = false;

    // No system of the suite's worlds splits its work, so the scheduler they are handed is the calling thread
    // alone and makes no thread.
    private readonly JobScheduler _worldJobs = new(threadCount: 1);

    private Profiler? _diagLoadProfiler;
    private MetricSampler? _diagLoadMetrics;
    private JsonLinesLog? _diagLoadLog;
    private World? _diagLoadWorld;
    private FixedMathLoad? _fixedMath;
    private DMathLoad? _dmath;
    private FMathDoubleLoad? _fmathDouble;
    private FMathFloatLoad? _fmathFloat;
    private RngDrawsLoad? _rngDraws;
    private EntityIdsLoad? _entityIds;
    private HashLoad? _hashLoad;

    /// <summary>
    /// The ticks the latest pass of <c>diag-load</c> ran, warm-up and measured, counted by the zones each
    /// tick of its world opens; none until it has run.
    /// </summary>
    public long DiagLoadTicksRun => (_diagLoadProfiler?.ZonesClosed ?? 0) / DiagModule.ZonesPerTick;

    /// <summary>
    /// Whether the world of the latest pass of <c>diag-load</c> checks its systems' store access; nothing
    /// until it has started. It does not: a pass measures the tick players get.
    /// </summary>
    public bool? DiagLoadChecksStoreAccess => _diagLoadWorld?.ChecksStoreAccess;

    /// <summary>
    /// How many ticks apart the world of the latest pass of <c>diag-load</c> checks its rules; nothing until
    /// it has started. Never: the switch a debug run has is off in a measured pass, and this scenario asks
    /// for no interval of its own.
    /// </summary>
    public int? DiagLoadCheckInterval => _diagLoadWorld?.CheckInterval;

    /// <summary>
    /// Whether the world of the latest pass of <c>diag-load</c> hashes every store every tick; nothing until
    /// it has started. It does not, for the same reason it leaves the store access check out.
    /// </summary>
    public bool? DiagLoadHashesEveryStoreEveryTick => _diagLoadWorld?.HashesEveryStoreEveryTick;

    /// <summary>The log lines the latest pass of <c>diag-load</c> wrote; none until it has run.</summary>
    public long DiagLoadLinesWritten => _diagLoadLog?.LinesWritten ?? 0;

    /// <summary>
    /// The log lines the latest pass of <c>diag-load</c> dropped for being over its log's limit: none, as
    /// long as the load is measured doing the work its baseline was stored with.
    /// </summary>
    public long DiagLoadLinesDropped => _diagLoadLog?.LinesDropped ?? 0;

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
    /// The raw bits of every result the latest pass of <c>decimal-math-double</c> folded; zero until it has
    /// run. A tick's 110,000 calls are the pass's whole work, so the fold says which ticks really ran:
    /// nothing in the loops can be dropped while its sum is read here.
    /// </summary>
    public long FMathDoubleAccumulated => _fmathDouble?.Accumulated ?? 0;

    /// <summary>
    /// The same for <c>decimal-math-float</c>, whose tick makes 70,000 calls; zero until it has run.
    /// </summary>
    public long FMathFloatAccumulated => _fmathFloat?.Accumulated ?? 0;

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
    /// The scenarios of both suites the engine brings, in the order one pass runs them (questions.md, A8).
    /// <c>econ bench</c> runs the ones whose pack is the suite it was asked for, so the rendering suite's
    /// scene (<see cref="SpritesLoadName"/>) takes no part in a pass of <see cref="Name"/>.
    /// </summary>
    public BenchmarkScenario[] Scenarios() =>
    [
        .. ScenariosOnTheTickThread(), .. JobsLoadOnOneThreadAndOnEight(), CoreLoadScenario(),
        CommandLoadScenarioOf(), CoreLoadInSessionScenario(), CoreLoadRunReportScenario(),
        CoreLoadReplayScenario(),
        .. CoreLoadWorldsVariants(), .. PeersLoadPair(), .. SweepLoadPair(), .. PublishLoadPair(),
        AutosaveLoadScenario(), .. QueryAndWatchScenarios(),
        SpritesLoadScenario(), ArtLoadScenario(), .. CoreLoadInvariantsVariants(),
    ];

    // The scenarios whose tick runs on the thread that calls it and no other. Apart from the two that hand
    // their tick to a job scheduler (EngineSuite.JobsLoad.cs), so neither list outgrows the length the build
    // allows a method.
    private BenchmarkScenario[] ScenariosOnTheTickThread() =>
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
        FMathDoubleScenario(),
        FMathFloatScenario(),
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
        ScheduleLoadScenario(),
        HashLoadScenario(),
        FieldImageScenario(),
        SerializeLoadScenario(),
        PackOrderScenario(),
        EntityLoadScenario(),
        ContentReadScenario(),
        RulesLoadScenario(),
        DefsLookupScenario(),
        ContentLoadScenario(),
        PatchedContentLoadScenario(),
    ];

    // A pass's schedulers and its logs have threads of their own, which end with the suite.
    public void Dispose()
    {
        _diagLoadMetrics?.Dispose();
        _diagLoadLog?.Dispose();
        _scheduleLoadMetrics?.Dispose();
        _scheduleLoadLog?.Dispose();
        _entityLoadMetrics?.Dispose();
        _entityLoadLog?.Dispose();
        _coreLoadMetrics?.Dispose();
        _coreLoadLog?.Dispose();
        _commandLoadMetrics?.Dispose();
        _commandLoadLog?.Dispose();
        DisposeCoreLoadInSession();
        _fieldImage?.Dispose();
        DisposeCoreLoadReplay();
        _runReport?.Dispose();
        DisposeSweepLoad();
        DisposeEveryRenderScene();
        DisposeTheGeneratedArt();
        _autosaveLoad?.Dispose();
        DisposeJobsLoad();
        DisposePeersLoad();
        DisposeCoreLoadInvariants();
        DisposeCoreLoadWorlds();
        this.DisposePublishLoad();
        this.DisposeLiveQuery();
        this.DisposeSnapshotQuery();
        this.DisposeWatchLoad();
        _worldJobs.Dispose();

        // Last: the run folders of every pass that wrote any are in it, and their files are closed above.
        _benchRuns?.Dispose();
    }

    // The two float-math scenarios, each made by a method of its own as the newest ones below are: the
    // per-function times and the fold take more lines than Scenarios() has room for.
    private BenchmarkScenario FMathDoubleScenario() =>
        new($"{Name}:decimal-math-double", FMathWarmUpTicks, FMathMeasuredTicks, FMathDoubleBudget, StartFMathDouble)
        {
            // The fold of the pass's results, in the same 16 hex digits rng-draws writes its own in: the
            // report then says which ticks really ran, and carries the one number a reader can compare
            // between two machines without running a test (goal.md, *Visibility*).
            Produced = () => FormattableString.Invariant($"0x{FMathDoubleAccumulated:X16}"),

            // And each function's own time beside the total, which is what the scenario is for: a reader sees
            // which of the eleven a tick is spent in (goal.md, *Visibility*).
            Systems = FMathDoubleFunctionTimes,
        };

    private BenchmarkScenario FMathFloatScenario() =>
        new($"{Name}:decimal-math-float", FMathWarmUpTicks, FMathMeasuredTicks, FMathFloatBudget, StartFMathFloat)
        {
            Produced = () => FormattableString.Invariant($"0x{FMathFloatAccumulated:X16}"),
            Systems = FMathFloatFunctionTimes,
        };

    // What each function of the latest pass cost per tick, and nothing before one has run: the scenario runs
    // no world, so its functions stand where a world scenario's systems do.
    private IReadOnlyList<ScenarioSystemTimes> FMathDoubleFunctionTimes() =>
        _fmathDouble?.FunctionTimes() ?? [];

    private IReadOnlyList<ScenarioSystemTimes> FMathFloatFunctionTimes() =>
        _fmathFloat?.FunctionTimes() ?? [];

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
        // line and for handing a full buffer over to the log's own thread, and not for a disk
        // (DiagLoadBenchmark). Its zones are captured and its lines are below the log's limit, so it does the
        // work it did when its baseline was stored.
        var profiler = new Profiler(time, RingCapacity) { Capturing = true };
        var metrics = new MetricSampler(RingCapacity);
        var log = new JsonLinesLog(Stream.Null, WorldId, LogLevel.Information, DiagLoadLogLinesPerTick);

        // A world of the engine's diag module alone: the pass's ticks are its ticks, so they carry everything
        // a tick of a world costs - the log context, the per-system timing and the tick's metric sample.
        // It keeps the measured ticks' times, so once the warm-up has rolled through the ring holds exactly
        // the ticks the report judges.
        var world = new WorldBuilder([new DiagModule()])
        {
            Seed = new WorldSeed(Seed),
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = profiler,
            Jobs = _worldJobs,
            ChunkSize = JobsLoad.ScenarioChunkSize,
            MaximumLiveEntityIds = MaximumLiveEntityIds,
            TimedTickCapacity = DiagLoadMeasuredTicks,
            ChecksStoreAccess = ChecksStoreAccess,
            HashesEveryStoreEveryTick = HashesEveryStoreEveryTick,
        }.Build();

        // A pass of its own for every start. Nothing starts a suite twice today — the verb makes a new one
        // for each run — but the runtime holds a sampler's meters until it is disposed, so a second start
        // disposes the pass before it and the last pass goes on dispose. The log's own thread ends the same way.
        _diagLoadMetrics?.Dispose();
        _diagLoadLog?.Dispose();
        _diagLoadProfiler = profiler;
        _diagLoadMetrics = metrics;
        _diagLoadLog = log;
        _diagLoadWorld = world;

        // The world numbers its own ticks from 0, as the pass does, so the tick it is handed is its own.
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

    // A pass of its own for every start, as the three above have. The start is where the pass's arguments are
    // drawn, so a tick calls the functions and does nothing else, and it is handed the host's clock: the load
    // times each function itself, the report having one time a tick and these needing eleven.
    private Action<long> StartFMathDouble(TimeProvider time)
    {
        var load = new FMathDoubleLoad(
            time, FMathWarmUpTicks, FMathMeasuredTicks, FMathDoubleLoad.CallsPerFunctionPerTick);
        _fmathDouble = load;

        return load.RunTick;
    }

    private Action<long> StartFMathFloat(TimeProvider time)
    {
        var load = new FMathFloatLoad(
            time, FMathWarmUpTicks, FMathMeasuredTicks, FMathFloatLoad.CallsPerFunctionPerTick);
        _fmathFloat = load;

        return load.RunTick;
    }

    // A pass of its own for every start, as the five above have. The start is where the pass's million
    // entity IDs are made, so a tick draws and does nothing else.
    private Action<long> StartRngDraws(TimeProvider time)
    {
        var load = new RngDrawsLoad();
        _rngDraws = load;

        return load.RunTick;
    }

    // A pass of its own for every start, as the six above have: the world a pass churns is filled in its
    // own start, so the first tick of a pass costs what the last one did. The tick takes no tick number -
    // the allocator's state is what moves a tick on - so the start wraps it once here rather than a tick
    // paying for anything.
    private Action<long> StartEntityIds(TimeProvider time)
    {
        var load = new EntityIdsLoad();
        _entityIds = load;

        return _ => load.RunTick();
    }

    // A pass of its own for every start, as the seven above have: the two 32 MB table stores of a pass are
    // made in its own start, so a tick writes and hashes and does nothing else.
    private Action<long> StartHashLoad(TimeProvider time)
    {
        var load = new HashLoad();
        _hashLoad = load;

        return load.RunTick;
    }
}
