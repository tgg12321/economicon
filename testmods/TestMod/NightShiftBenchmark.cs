// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace TestMod;

/// <summary>
/// The stand-in mod's fourth benchmark scenario, <c>testmod:night-shift</c>: one tick of a <c>core-load</c>
/// world the mod's own module joins, so what the mod's system costs inside a world has a number of its own
/// and is reported the way the engine's world scenarios are - the order its systems ran in, each one's
/// times and the world's final state hash, through the same public path. There is no registry a module adds
/// a scenario to: a mod declares its scenario in its own pack and hands it to <c>econ bench</c> in-process,
/// as its other three are, until the mod loader exists (M6). It keeps what the latest pass made, so nothing
/// a pass made outlives it.
/// </summary>
public sealed class NightShiftBenchmark : IDisposable
{
    /// <summary>The entities of the load the shift joins, over the load's four archetypes.</summary>
    public const int Entities = 400;

    /// <summary>How many of them one tick removes, and how many it spawns in their place.</summary>
    public const int ChurnPerTick = 40;

    /// <summary>The rows of the load's field store, which its fold still cuts several chunks of.</summary>
    public const int FieldRows = 64;

    /// <summary>The elements a chunk of the pass's parallel work holds.</summary>
    public const int ChunkSize = 16;

    /// <summary>
    /// The threads the pass's pool has: two, so a chunk runs beside another chunk and a mod's world is
    /// measured on a pool as the engine's own is, at a size a fast test runs the whole of.
    /// </summary>
    public const int Threads = 2;

    // The size of one pass. The tick counts are the engine scenarios' and for their reasons: an odd count of
    // measured ticks puts the median on the middle tick rather than the lower of two, and five warm-up ticks
    // fill caches - here they also grow the world's command buffer to the commands a churning tick records,
    // so no measured tick of the pass grows it (EngineSuite).
    private const int WarmUpTicks = 5;
    private const int MeasuredTicks = 101;

    // Which seed it is changes nothing the scenario measures - a draw costs the same from any seed - and
    // fixing it is what makes a pass's own numbers the same on every machine.
    private const ulong Seed = 1;

    // Test data for a stand-in mod, not a budget anyone approved: a tick of this world is a fraction of a
    // millisecond on any machine the suite runs on, and the maximum is held to one frame at 144 fps, which
    // is what any tick must keep (docs/design, section 9). That frame is 6.9 ms, written as whole
    // milliseconds and microseconds: the overload that takes one number takes a double, which tier L code
    // must not hold (PricingBenchmark).
    private static readonly TickBudget Budget = new(
        Median: TimeSpan.FromMilliseconds(2),
        Percentile99: TimeSpan.FromMilliseconds(3),
        Maximum: TimeSpan.FromMilliseconds(6, 900));

    private readonly JobScheduler _jobs = new(Threads);
    private MetricSampler? _metrics;
    private JsonLinesLog? _log;
    private World? _world;

    /// <summary>
    /// What every station of the shift has tallied in the latest pass, added up; nothing until it has run.
    /// A tick tallies every station, so the total says which ticks really ran: nothing in the mod's system
    /// can be dropped while it is read here.
    /// </summary>
    public long Tallied
    {
        get
        {
            if (_world is null)
            {
                return 0;
            }

            var tally = (TableStore)_world.GetStore(NightShiftModule.Tally);
            var total = 0L;
            foreach (var station in tally.Read<long>(NightShiftModule.TalliedColumn))
            {
                total = checked(total + station);
            }

            return total;
        }
    }

    /// <summary>The mod's scenario; nothing runs until <c>econ bench</c> starts it.</summary>
    public BenchmarkScenario Scenario() =>
        new($"{NightShiftModule.System}", WarmUpTicks, MeasuredTicks, Budget, Start)
        {
            // The three things every world scenario's report carries, read through the engine's own path
            // (goal.md, *Done when*, "Visibility"): a mod's world is reported like the engine's.
            Systems = () => _world is null ? [] : WorldSystemTimes.Of(_world),
            StateHashes = () => WorldStateHashes.Of(_world!),
            Produced = () => Tallied.ToString(CultureInfo.InvariantCulture),
        };

    // The pool outlives the worlds it ran, so it goes last; the log goes after the stream it writes, so
    // every line of a pass is in the stream first.
    public void Dispose()
    {
        _metrics?.Dispose();
        _log?.Dispose();
        _jobs.Dispose();
    }

    // A pass of its own for every start, as the mod's other scenarios have: the world a pass churns is built
    // and filled in its own start, so the first tick of a pass costs what the last one does. Filling takes a
    // tick of the world per churn of entities, and those ticks are the world's setup and no tick the pass
    // measures.
    private Action<long> Start(TimeProvider time)
    {
        var load = new CoreLoadModule(Entities, ChurnPerTick, FieldRows);
        var metrics = new MetricSampler(capacity: 8);
        var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);

        // A module registers the parts of one world, so every pass gets modules of its own.
        var world = new WorldBuilder([load, new NightShiftModule()])
        {
            Seed = new WorldSeed(Seed),
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(time, capacity: 64, Threads),
            Jobs = _jobs,
            ChunkSize = ChunkSize,
            MaximumLiveEntityIds = load.Entities + NightShiftModule.Crates,
            StartingEntityRows = load.EntitiesPerArchetype,
            StartingEntityCommands = load.ChurnPerTick + NightShiftModule.Crates,
            TimedTickCapacity = MeasuredTicks,

            // Every store hashed every tick, and the one hash tick the report's state hash reads: the
            // engine's own core-load world is built the same way (EngineSuite).
            CheckpointInterval = 1,
            HashTickCapacity = 1,

            // A pass measures the tick players get, as every world the engine's suite builds does: the
            // world's check on which stores a system touches is a test's and a development run's.
            ChecksStoreAccess = false,
        }.Build();
        for (var fill = 0; fill < load.FillTicks; fill++)
        {
            world.Advance();
        }

        // A sampler holds its meters and a log its own thread until each is disposed, so the pass before
        // this one goes now and the last one goes on dispose.
        _metrics?.Dispose();
        _log?.Dispose();
        _metrics = metrics;
        _log = log;
        _world = world;

        return _ => world.Advance();
    }
}
