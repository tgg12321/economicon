// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The suite's entity scenario, <c>engine:entity-load</c>, and the pass it runs. In a file of its own because
/// it is the one scenario of the suite whose world is filled before a pass measures it: 100,000 entities in
/// four archetypes, which its own start spawns through the same command buffer a measured tick records into
/// (work/m1-entities/progress.md, T9 and T10).
/// </summary>
public sealed partial class EngineSuite
{
    // The report's name for the entities a pass left alive, which entity-load and core-load both count.
    private const string LiveEntityCountName = "liveEntityCount";

    private MetricSampler? _entityLoadMetrics;
    private JsonLinesLog? _entityLoadLog;
    private World? _entityLoadWorld;

    /// <summary>
    /// The entities the world of the latest pass of <c>entity-load</c> holds; none until it has run. Every
    /// tick of a pass removes as many entities as it spawns, so a pass ends at the size it churns at and a
    /// lost spawn or removal shows here.
    /// </summary>
    public int EntityLoadLiveCount => _entityLoadWorld?.Entities.LiveCount ?? 0;

    // The scenario as the suite hands it over, as pack-order's is.
    private BenchmarkScenario EntityLoadScenario() =>
        new($"{Name}:entity-load", EntityLoadWarmUpTicks, EntityLoadMeasuredTicks, EntityLoadBudget,
            StartEntityLoad)
        {
            // What the update of 100,000 entities took and what recording the tick's churn took, which the
            // report turns into each system's median, 99th percentile and maximum (goal.md, *Done when*,
            // item 8). The apply itself is in neither: the world applies the buffer between the two runs of
            // systems, so the tick's own time is above the sum of its systems'.
            Systems = () => SystemTimesOf(_entityLoadWorld),
            StateHashes = () => StateHashesOf(_entityLoadWorld),

            // The entities the pass left alive, a number in a field of its own: 100,000 by construction, so
            // a lost spawn or removal shows (goal.md, *Done when*, item 8).
            Counts = EntityLoadCounts,
        };

    // Out of the scenario above so its list of fields stays short, as hash-load's counts are.
    private Dictionary<string, long> EntityLoadCounts() =>
        new(StringComparer.Ordinal) { [LiveEntityCountName] = EntityLoadLiveCount };

    // A pass of its own for every start, as the suite's other scenarios have: the world a pass churns is filled in its own
    // start, so the first tick of a pass costs what the last one does. Filling takes a tick of the world per
    // thousand entities, through the same command buffer a measured tick records into, and those ticks are
    // the world's setup and not ticks the pass measures.
    private Action<long> StartEntityLoad(TimeProvider time)
    {
        var profiler = new Profiler(time, RingCapacity);
        var metrics = new MetricSampler(RingCapacity);
        var log = new JsonLinesLog(Stream.Null, WorldId, LogLevel.Information);
        var load = new EntityLoadModule();
        var world = new WorldBuilder([load])
        {
            Seed = new WorldSeed(Seed),
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = profiler,
            Jobs = _worldJobs,
            ChunkSize = JobsLoad.ScenarioChunkSize,
            MaximumLiveEntityIds = load.Entities,
            StartingEntityRows = load.EntitiesPerArchetype,
            StartingEntityCommands = load.ChurnPerTick,
            TimedTickCapacity = EntityLoadMeasuredTicks,
            ChecksStoreAccess = ChecksStoreAccess,
            HashesEveryStoreEveryTick = HashesEveryStoreEveryTick,
        }.Build();
        for (var fill = 0; fill < load.FillTicks; fill++)
        {
            world.Advance();
        }

        // A pass of its own for every start, as diag-load has: the sampler holds its meters and the log its
        // thread until they are disposed, so the pass before this one goes now and the last one on dispose.
        _entityLoadMetrics?.Dispose();
        _entityLoadLog?.Dispose();
        _entityLoadMetrics = metrics;
        _entityLoadLog = log;
        _entityLoadWorld = world;

        return _ => world.Advance();
    }
}
