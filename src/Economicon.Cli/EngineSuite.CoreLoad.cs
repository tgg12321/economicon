// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The suite's whole-system scenario, <c>engine:core-load</c>: one world at the size the epic names -
/// 100,000 entities in four archetypes, ten systems that each visit every one of them in parallel chunks,
/// a field store of 65,536 rows, 1,000 removals and 1,000 spawns a tick, every store hashed every tick - on
/// the suite's pool of eight worker threads (goal.md, *Performance*). In a file of its own, as the eight-world
/// diagnostics variants are (EngineSuite.CoreLoadWorlds.cs).
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The name of the scenario, which <c>command-load</c>'s allowance is read against.</summary>
    public const string CoreLoadName = $"{Name}:core-load";

    private MetricSampler? _coreLoadMetrics;
    private JsonLinesLog? _coreLoadLog;
    private World? _coreLoadWorld;
    private WorkerBytes? _coreLoadWorkers;

    /// <summary>
    /// The entities the world of the latest pass of <c>core-load</c> holds; none until it has run. A pass
    /// ends at the size it churns at, so a lost spawn or removal shows here.
    /// </summary>
    public int CoreLoadLiveCount => _coreLoadWorld?.Entities.LiveCount ?? 0;

    /// <summary>
    /// How often the world of the latest pass of <c>core-load</c> hashes its stores; nothing until it has
    /// started. Every tick: the scenario hands its world the interval, and the goal's shape is every store
    /// hashed every tick (goal.md, *Done when*).
    /// </summary>
    public int? CoreLoadCheckpointInterval => _coreLoadWorld?.CheckpointInterval;

    // The scenario as the suite hands it over, as entity-load's is. The report carries what each of its
    // twelve systems took, the state its last tick left - the world's final state hash and every store's -
    // and the entities it left alive.
    private BenchmarkScenario CoreLoadScenario() =>
        new(CoreLoadName, CoreLoadWarmUpTicks, CoreLoadMeasuredTicks, CoreLoadBudget, StartCoreLoad)
        {
            ParallelWork = CoreLoadWork,
            Systems = () => SystemTimesOf(_coreLoadWorld),

            // The tick hands its chunks to the suite's pool, whose threads no other thread can read the
            // count of: the pass reads them itself, and the verb holds their bytes to the zero-byte rule
            // with the tick thread's own (goal.md, *Done when*, "Allocation").
            AllocatedOnOtherThreads = () => _coreLoadWorkers?.Read() ?? 0,
            StateHashes = () => StateHashesOf(_coreLoadWorld),
            Counts = CoreLoadCounts,
        };

    // Out of the scenario above so its list of fields stays short, as entity-load's counts are.
    private Dictionary<string, long> CoreLoadCounts() =>
        new(StringComparer.Ordinal) { [LiveEntityCountName] = CoreLoadLiveCount };

    // A pass of its own for every start, as the suite's other world scenarios have: the world a pass churns
    // is built and filled in its own start, so the first tick of a pass costs what the last one does.
    // Filling takes a tick of the world per thousand entities, through the same command buffer a measured
    // tick records into, and those ticks are the world's setup and not ticks the pass measures.
    private Action<long> StartCoreLoad(TimeProvider time)
    {
        var module = new CoreLoadModule();
        var metrics = new MetricSampler(RingCapacity);
        var log = new JsonLinesLog(Stream.Null, WorldId, LogLevel.Information);
        var world = ACoreLoadWorldFilledToSize(time, module, metrics, log, ChecksStoreAccess);

        // A pass of its own for every start, as diag-load has: the sampler holds its meters and the log its
        // thread until they are disposed, so the pass before this one goes now and the last one on dispose.
        _coreLoadMetrics?.Dispose();
        _coreLoadLog?.Dispose();
        _coreLoadMetrics = metrics;
        _coreLoadLog = log;
        _coreLoadWorld = world;

        // One reading of the pool for every pass, as everything else of a pass is made here. Made after the
        // fill ticks, so the threads it meets are the threads that will run the measured ticks.
        _coreLoadWorkers = new WorkerBytes(_coreLoadJobs, CoreLoadThreads);

        return _ => world.Advance();
    }

    // The scenario's world, filled to the size it churns at: built here rather than in the start above so
    // that the same world is what the session scenario plays (EngineSuite.CoreLoadInSession.cs) and the two
    // medians of one pass differ by the session alone. Filling takes a tick of the world per thousand
    // entities, through the same command buffer a measured tick records into, and those ticks are the
    // world's setup and not ticks the pass measures.
    private World ACoreLoadWorldFilledToSize(
        TimeProvider time, CoreLoadModule module, MetricSampler metrics, JsonLinesLog log, bool checksStoreAccess)
    {
        var world = new WorldBuilder([module])
        {
            Seed = new WorldSeed(Seed),
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(time, RingCapacity, CoreLoadThreads),
            Jobs = _coreLoadJobs,
            ChunkSize = CoreLoadModule.ScenarioChunkSize,
            MaximumLiveEntityIds = module.Entities,
            StartingEntityRows = module.EntitiesPerArchetype,
            StartingEntityCommands = module.ChurnPerTick,
            TimedTickCapacity = CoreLoadMeasuredTicks,

            // Every store hashed every tick, which is the goal's shape (goal.md, *Done when*). The trail is
            // read once after the pass, through the world's state hashes, so it keeps the last hash tick
            // alone, as the eight worlds' trails do (CoreLoadWorlds).
            CheckpointInterval = CoreLoadHashesEveryTick,
            HashTickCapacity = 1,
            ChecksStoreAccess = checksStoreAccess,
            HashesEveryStoreEveryTick = HashesEveryStoreEveryTick,
        }.Build();
        for (var fill = 0; fill < module.FillTicks; fill++)
        {
            world.Advance();
        }

        return world;
    }
}
