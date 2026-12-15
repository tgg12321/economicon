// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// Eight full-size <c>core-load</c> worlds, seeds 1 to 8, advanced one after another on one shared job
/// scheduler: the shape the engine's diagnostics are measured on (work/m1-jobs/goal.md, *Done when*,
/// "Diagnostics budget measured and proposed"). Each world is built the way the benchmark suite builds one,
/// and with the diagnostics on it also carries the engine's own diagnostics load
/// (<see cref="DiagModule"/>): the zones, metric values and log lines of a tick that is being watched, with a
/// metric sample taken at the end of every tick as <c>diag-load</c>'s own world takes one. The scheduler
/// stays the caller's; everything else here is disposed with the load.
/// </summary>
internal sealed class CoreLoadWorlds : IDisposable
{
    /// <summary>The worlds one tick of the load advances (goal.md, *Done when*).</summary>
    public const int Worlds = 8;

    // The settings every world of the load is built with, which were the engine's own defaults until this
    // load named them. Named here because the content variant's pack carries these very numbers
    // (CoreLoadWorldsContent): the worlds that read their settings out of content and the worlds that take
    // them from the host must run the same work, or their times say nothing about each other, and a default
    // that moves inside the engine would otherwise move one of them and not the other. The chunk size is the
    // module's, as it is for every core-load world.

    /// <summary>How many ticks apart a world hashes a store between its checkpoints: every tick.</summary>
    public const int WorldStoreHashInterval = 1;

    /// <summary>The commands a world holds queued; no system of the load submits one.</summary>
    public const int WorldCommandCapacity = 4_096;

    /// <summary>The payload bytes those queued commands hold between them.</summary>
    public const int WorldCommandPayloadByteCapacity = 65_536;

    /// <summary>The payload bytes one of them may carry.</summary>
    public const int WorldCommandPayloadByteLimit = 1_024;

    /// <summary>The sim events of one type a world's systems may publish in a tick.</summary>
    public const int WorldEventCapacity = 8_192;

    // What a world's log may write in a tick: twice what the diagnostics load writes, as diag-load's own
    // world allows, so the lines are written below the limit rather than dropped at it
    // (EngineSuite.Budgets.cs).
    private const int LogLinesPerTick = 2 * DiagModule.LinesPerTick;

    // The zones each world's profiler keeps per thread, the ring diag-load's world is measured with: a
    // recorded zone overwrites the oldest, so the capacity is what the records cost and not what a zone does
    // (EngineSuite.RingCapacity, kept here because this load's worlds are eight and their rings are per
    // thread).
    private const int ZoneRingCapacity = 4_096;

    private readonly World[] _worlds = new World[Worlds];
    private readonly Profiler[] _profilers = new Profiler[Worlds];
    private readonly MetricSampler[] _samplers = new MetricSampler[Worlds];
    private readonly JsonLinesLog[] _logs = new JsonLinesLog[Worlds];

    // The module is the eight worlds' shape and their size, so the load reads its fill ticks and its numbers
    // from one of them.
    private readonly CoreLoadModule _module = new();

    /// <summary>
    /// Builds the eight worlds, which hold no entity until the load is <see cref="Filled"/>.
    /// </summary>
    /// <param name="jobs">The pool every world's systems split their chunks across.</param>
    /// <param name="threadCount">
    /// The threads <paramref name="jobs"/> has, which each world's profiler is made for: a chunk zone is
    /// recorded under the number of the thread that ran it (<see cref="Profiler"/>).
    /// </param>
    /// <param name="time">The host's clock, the only one the worlds and their profilers read.</param>
    /// <param name="withDiagnostics">
    /// Whether each world makes the diagnostics load's zone, metric and log calls on top of its own work.
    /// With it off no system of a world makes one, which is what the two variants that do are measured
    /// against.
    /// </param>
    /// <param name="capturing">
    /// Whether each world's profiler records the zones it is asked for. Off, a zone costs the one check
    /// (<see cref="Profiler.Capturing"/>); on, every zone is recorded.
    /// </param>
    /// <param name="sampleCapacity">How many ticks of metric samples each world's sampler holds.</param>
    /// <param name="timedTicks">
    /// How many ticks of its systems' times each world holds: the measured ticks of a pass, so that what the
    /// report takes a median, a 99th percentile and a maximum from is the ticks it judges and no other.
    /// </param>
    /// <param name="defs">
    /// The defs all eight worlds are built on, handed to every module of every one of them as it registers
    /// and never copied (<see cref="WorldBuilder.Defs"/>). Where they hold a world settings def, the eight
    /// read their settings out of it instead of from the numbers named here; a database of no defs, which is
    /// what the engine's other worlds are built on, leaves those numbers standing.
    /// </param>
    public CoreLoadWorlds(
        JobScheduler jobs, int threadCount, TimeProvider time, bool withDiagnostics, bool capturing,
        int sampleCapacity, int timedTicks, DefDatabase defs)
    {
        for (var world = 0; world < Worlds; world++)
        {
            Build(world, jobs, threadCount, time, withDiagnostics, capturing, sampleCapacity, timedTicks, defs);
        }
    }

    /// <summary>
    /// The zones every world's profiler has closed: none at all with the diagnostics off, and none with
    /// them on while the capture is off, since a zone that records nothing closes nothing.
    /// </summary>
    public long ZonesClosed
    {
        get
        {
            var zones = 0L;
            foreach (var profiler in _profilers)
            {
                zones += profiler.ZonesClosed;
            }

            return zones;
        }
    }

    /// <summary>The log lines every world has written: none at all with the diagnostics off.</summary>
    public long LinesWritten => OverTheLogs(static log => log.LinesWritten);

    /// <summary>
    /// The log lines every world has dropped for being over its log's limit: none, as long as the load runs
    /// below the limit its logs are built with.
    /// </summary>
    public long LinesDropped => OverTheLogs(static log => log.LinesDropped);

    /// <summary>
    /// The metric series every world's sampler holds: none at all with the diagnostics off, since nothing
    /// else in a <c>core-load</c> world records a metric.
    /// </summary>
    public int SeriesCount
    {
        get
        {
            var series = 0;
            foreach (var sampler in _samplers)
            {
                series += sampler.SeriesCount;
            }

            return series;
        }
    }

    /// <summary>
    /// How many defs the eight worlds were built on, as the database they were handed counts them: none
    /// where the host handed them no content.
    /// </summary>
    public int DefsLoaded => _worlds[0].Defs.Count;

    /// <summary>
    /// How many def objects the eight worlds hold between them, counted by reference: the same number as
    /// <see cref="DefsLoaded"/> for as long as the eight share the database they were handed, and eight
    /// times it if a world ever came to hold a copy of the defs instead (work/m3-world-content/goal.md,
    /// *Performance*, the defs held once per process and not per world). Walks every def of every world and
    /// allocates while it counts, so it is read after a pass and never inside a tick.
    /// </summary>
    public int DefsHeldByTheWorlds()
    {
        var held = new HashSet<object>(ReferenceEqualityComparer.Instance);
        foreach (var world in _worlds)
        {
            var defs = world.Defs;
            for (var slot = 0; slot < defs.Count; slot++)
            {
                held.Add(defs.Get<object>(slot));
            }
        }

        return held.Count;
    }

    /// <summary>
    /// The parallel work one tick of the eight worlds does on a pool of <paramref name="threadCount"/>
    /// threads: the chunk size every world is handed and the chunks a tick cuts its work into, which is each
    /// world's ten visit passes over its entities and its two passes over its field store, eight times over.
    /// </summary>
    public static ParallelWork WorkOn(int threadCount)
    {
        var chunksOfAWorld = new CoreLoadModule().ChunksPerTick(CoreLoadModule.ScenarioChunkSize);

        return new ParallelWork(threadCount, CoreLoadModule.ScenarioChunkSize, Worlds * chunksOfAWorld);
    }

    /// <summary>
    /// Runs each world's fill ticks, which are the load's setup and no tick of a pass, and answers the load.
    /// Every world was built before the first of them filled, so the eight share the pool from that tick on
    /// as they do from the first measured one.
    /// </summary>
    public CoreLoadWorlds Filled()
    {
        for (var fill = 0; fill < _module.FillTicks; fill++)
        {
            RunTick();
        }

        return this;
    }

    /// <summary>Advances all eight worlds, in seed order. Each world numbers its own ticks.</summary>
    public void RunTick()
    {
        foreach (var world in _worlds)
        {
            world.Advance();
        }
    }

    /// <summary>
    /// What each system of the eight worlds took on every tick they hold, added up over the worlds: one tick
    /// of this load is the eight advanced, so what a system cost that tick is what it cost in all of them
    /// (the owner, 2026-12-06: the cost of the whole process's tick, never of one world). Read after a pass,
    /// through the path every world scenario reports its systems by.
    /// </summary>
    public ScenarioSystemTimes[] SystemTimes() => WorldSystemTimes.Over(_worlds);

    /// <summary>
    /// The eight worlds' final state hashes, each under its world's seed and folded into one number, read
    /// after a pass. A world's state is what its ticks did, so the same number from all three variants says
    /// the diagnostics touched no simulation; a pass that skipped a tick reaches another number. Read through
    /// the path every world scenario reports its state by.
    /// </summary>
    /// <exception cref="InvalidOperationException">A world has closed no hash tick yet.</exception>
    public ScenarioStateHashes StateHashes() => WorldStateHashes.Over(_worlds);

    public void Dispose()
    {
        // A sampler holds its meters and a log its own writing thread until each is disposed; the log goes
        // after the stream it writes, so every line of a pass is in the stream first.
        foreach (var sampler in _samplers)
        {
            sampler.Dispose();
        }

        foreach (var log in _logs)
        {
            log.Dispose();
        }
    }

    private void Build(
        int world, JobScheduler jobs, int threadCount, TimeProvider time, bool withDiagnostics, bool capturing,
        int sampleCapacity, int timedTicks, DefDatabase defs)
    {
        var profiler = new Profiler(time, ZoneRingCapacity, threadCount) { Capturing = capturing };
        var log = new JsonLinesLog(Stream.Null, world + 1, LogLevel.Information, LogLinesPerTick);
        var sampler = new MetricSampler(sampleCapacity);
        _profilers[world] = profiler;
        _logs[world] = log;
        _samplers[world] = sampler;
        _worlds[world] = new WorldBuilder(Modules(withDiagnostics))
        {
            // Seeds 1 to 8: eight worlds of the same shape whose every draw differs (goal.md, *Done when*).
            Seed = new WorldSeed((ulong)world + 1),
            Time = time,
            Log = log,
            Metrics = sampler,
            Profiler = profiler,
            Jobs = jobs,

            // The settings of a world of this load, which its content variant's pack carries the same
            // numbers for (the constants above). Named before the defs, so a database that holds a world
            // settings def is what the world ends up on.
            ChunkSize = CoreLoadModule.ScenarioChunkSize,
            StoreHashInterval = WorldStoreHashInterval,
            CommandCapacity = WorldCommandCapacity,
            CommandPayloadByteCapacity = WorldCommandPayloadByteCapacity,
            CommandPayloadByteLimit = WorldCommandPayloadByteLimit,
            EventCapacity = WorldEventCapacity,
            Defs = defs,
            MaximumLiveEntityIds = _module.Entities,
            StartingEntityRows = _module.EntitiesPerArchetype,
            StartingEntityCommands = _module.ChurnPerTick,

            // The measured ticks of a pass, so the report's numbers for a system are of the ticks it judges
            // (SystemTimes). The trail is read once at the end, through the world's final state hash, so one
            // hash tick is all a world keeps.
            TimedTickCapacity = timedTicks,
            HashTickCapacity = 1,

            // A pass measures the tick players get, as every world of the suite does (EngineSuite). These
            // worlds checkpoint every tick, so leaving the per-store hash out changes no hash they compare.
            ChecksStoreAccess = false,
            HashesEveryStoreEveryTick = false,
        }.Build();
    }

    // A module registers the parts of one world, so each world gets its own core-load module; the one the
    // load keeps is for its numbers alone.
    private static IReadOnlyList<IModule> Modules(bool withDiagnostics)
    {
        var module = new CoreLoadModule();
        return withDiagnostics ? [module, new DiagModule()] : [module];
    }

    private long OverTheLogs(Func<JsonLinesLog, long> of)
    {
        var lines = 0L;
        foreach (var log in _logs)
        {
            lines += of(log);
        }

        return lines;
    }
}
