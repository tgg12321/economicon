// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// One pass of <c>save-load</c>: one save of <c>autosave-load</c>'s world written to a file before the first
/// tick, and that save loaded into a world built fresh for every tick - read, decompress, check, remap and
/// restore (goal.md, <c>How it is measured</c>, the load budget). The world the save is of, its fill and the
/// writing of the file are done here, outside the timing, and the empty world a tick loads into is built
/// between ticks, so what a tick costs is the load alone.
/// </summary>
internal sealed class SavedWorldLoad : IDisposable
{
    // Room for every zone a load opens without the ring wrapping: five stages, three of which the loader
    // records more than once (SaveZones), and nothing else runs on this thread.
    private const int ZoneCapacity = 64;

    // The stages of a load, each with the name its time is reported under. A stage the loader records more
    // than once in one load is summed into its own entry, which is what SaveZones asks a reader to do.
    private static readonly (string Zone, string Count)[] Stages =
    [
        (SaveZones.Read, "readNanoseconds"),
        (SaveZones.Decompress, "decompressNanoseconds"),
        (SaveZones.Check, "checkNanoseconds"),
        (SaveZones.Remap, "remapNanoseconds"),
        (SaveZones.Restore, "restoreNanoseconds"),
    ];

    private readonly TimeProvider _time;
    private readonly JobScheduler _jobs;
    private readonly int _threads;
    private readonly int _warmUpTicks;
    private readonly JsonLinesLog _log;
    private readonly MetricSampler _savedMetrics;
    private readonly string _file;
    private readonly long[] _stageTimestamps = new long[Stages.Length];

    private MetricSampler? _metrics;
    private World? _into;
    private World? _loaded;
    private long _buildTimestamps;
    private long _worldsBuilt;
    private long _loadsMeasured;
    private long _loadsMatched;
    private long _allocatedBytes;
    private long _collectionsOfGeneration0;
    private long _collectionsOfGeneration1;
    private long _collectionsOfGeneration2;

    /// <summary>
    /// Builds and fills the world, then writes one save of it to a file of its own.
    /// <paramref name="jobs"/> is the pool the fill splits its work over and stays the caller's to dispose;
    /// <paramref name="warmUpTicks"/> is how many of the pass's loads are warm-ups, whose stages, bytes and
    /// collections are nobody's.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="time"/> or <paramref name="jobs"/> is none.</exception>
    public SavedWorldLoad(TimeProvider time, JobScheduler jobs, int threads, int warmUpTicks)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(jobs);
        _time = time;
        _jobs = jobs;
        _threads = threads;
        _warmUpTicks = warmUpTicks;

        // To nowhere, as every world scenario's log goes (AutosaveLoad), and one this pass's worlds share:
        // the world a tick loads into is built and dropped a tick, and none of them writes a line of its own.
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        _savedMetrics = new MetricSampler(capacity: 8);
        var core = new CoreLoadModule();
        var saved = BuildAWorld(core, _savedMetrics, capturing: false);
        for (var fill = 0; fill < core.FillTicks; fill++)
        {
            saved.Advance();
        }

        SavedStateHash = saved.FinalStateHash();
        SavedTick = saved.Tick;

        var contents = new SaveContents
        {
            Snapshot = WorldSnapshot.Of(saved),
            Modules = SavedModule.AllOf(saved),
            Stores = SavedStoreVersion.AllOf(saved),
        };
        _file = Path.Combine(
            Path.GetTempPath(), FormattableString.Invariant($"economicon-save-load-{Guid.NewGuid():N}.save"));
        var writing = time.GetTimestamp();
        using (var to = File.Create(_file))
        {
            SaveWriter.Write(to, contents);
        }

        WriteTimestamps = time.GetTimestamp() - writing;
        SaveBytes = new FileInfo(_file).Length;
    }

    /// <summary>The state hash the world stood at when the save was written.</summary>
    public ulong SavedStateHash { get; }

    /// <summary>The tick the world stood at when the save was written.</summary>
    public long SavedTick { get; }

    /// <summary>The size of the save file every load of the pass reads.</summary>
    public long SaveBytes { get; }

    /// <summary>What writing that file cost, in the clock's own timestamps.</summary>
    public long WriteTimestamps { get; }

    /// <summary>The state hash the last measured load left its world at, or zero before one.</summary>
    public ulong LoadedStateHash { get; private set; }

    /// <summary>
    /// Builds the empty world the next tick loads into and drops the one the tick before loaded into, so a
    /// pass never holds two worlds of a hundred megabytes at once. Between ticks: the build is reported
    /// beside the load and is no part of it (goal.md, <c>How it is measured</c>).
    /// </summary>
    public void BuildTheWorldToLoadInto(long tick)
    {
        this.TakeWhatTheLastLoadRecorded();

        // The sampler of the world that is going, not the world's: the runtime holds a sampler's meters
        // until it is disposed, and the world it sampled never ticks again (EngineSuite.StartDiagLoad).
        _metrics?.Dispose();
        var metrics = new MetricSampler(capacity: 8);
        var building = _time.GetTimestamp();
        var world = BuildAWorld(new CoreLoadModule(), metrics, capturing: true);
        var built = _time.GetTimestamp() - building;
        _metrics = metrics;
        _into = world;
        if (tick < _warmUpTicks)
        {
            return;
        }

        _buildTimestamps += built;
        _worldsBuilt++;
    }

    /// <summary>
    /// One tick of the pass: the whole save read off the file and restored into the world built for this
    /// tick. The bytes and the collections of a measured load are counted around it, which costs a handful
    /// of counter reads inside the tick and is the only way to price the load rather than the world builds
    /// the pass does between its ticks.
    /// </summary>
    /// <exception cref="InvalidOperationException">No world was built for this tick to load into.</exception>
    public void RunLoad(long tick)
    {
        var world = _into ?? throw new InvalidOperationException(
            "The pass has no world to load into: a tick ran before the world of that tick was built.");
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        var generation0 = GC.CollectionCount(0);
        var generation1 = GC.CollectionCount(1);
        var generation2 = GC.CollectionCount(2);

        using (var from = File.OpenRead(_file))
        {
            var load = new SaveLoad(from, world, new SaveReadLimits());
            load.ReadTheSave();
            load.RestoreTheWorld();
        }

        if (tick < _warmUpTicks)
        {
            return;
        }

        _allocatedBytes += GC.GetAllocatedBytesForCurrentThread() - allocated;
        _collectionsOfGeneration0 += GC.CollectionCount(0) - generation0;
        _collectionsOfGeneration1 += GC.CollectionCount(1) - generation1;
        _collectionsOfGeneration2 += GC.CollectionCount(2) - generation2;
        _loaded = world;
    }

    /// <summary>
    /// What the pass's measured loads cost, stage by stage, beside the write and the world builds they were
    /// not charged for, and whether each of them left the world at the hash the save was written at.
    /// </summary>
    public IReadOnlyDictionary<string, long> Counts()
    {
        this.TakeWhatTheLastLoadRecorded();
        var frequency = _time.TimestampFrequency;
        var counts = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["saveBytes"] = SaveBytes,
            ["saveWriteNanoseconds"] = ScenarioMeasurement.Nanoseconds(WriteTimestamps, frequency),
            ["emptyWorldBuildNanoseconds"] = ScenarioMeasurement.Nanoseconds(_buildTimestamps, frequency),
            ["emptyWorldsBuilt"] = _worldsBuilt,
            ["loadsMeasured"] = _loadsMeasured,
            ["loadsWhoseStateHashMatched"] = _loadsMatched,
            ["loadAllocatedBytes"] = _allocatedBytes,
            ["collectionsOfGeneration0"] = _collectionsOfGeneration0,
            ["collectionsOfGeneration1"] = _collectionsOfGeneration1,
            ["collectionsOfGeneration2"] = _collectionsOfGeneration2,
        };
        for (var stage = 0; stage < Stages.Length; stage++)
        {
            counts[Stages[stage].Count] = ScenarioMeasurement.Nanoseconds(_stageTimestamps[stage], frequency);
        }

        return counts;
    }

    /// <summary>
    /// The save the pass loaded and where its loads left the world: a reader of the report sees both hashes
    /// and not only that they agreed.
    /// </summary>
    public string WhatItLoaded()
    {
        this.TakeWhatTheLastLoadRecorded();
        return FormattableString.Invariant(
            $"loaded {SaveBytes} bytes {_loadsMeasured} times, {_loadsMatched} of them to state hash 0x{LoadedStateHash:X16} at tick {SavedTick}, saved at 0x{SavedStateHash:X16}");
    }

    /// <summary>Whether every measured load restored the world the save was written of.</summary>
    public IReadOnlyList<string> Faults()
    {
        this.TakeWhatTheLastLoadRecorded();
        return StateHashFaults(_loadsMeasured, _loadsMatched, SavedStateHash, LoadedStateHash);
    }

    /// <summary>
    /// The faults of a pass whose loads did not all restore the state hash the save was written at. A load
    /// that leaves the world somewhere else has not loaded the save however fast it was, so this fails the
    /// scenario as a broken budget does (goal.md, <c>How it is measured</c>).
    /// </summary>
    public static IReadOnlyList<string> StateHashFaults(
        long loadsMeasured, long loadsMatched, ulong saved, ulong loaded)
    {
        if (loadsMeasured == 0)
        {
            return ["no measured tick of the pass loaded the save, so nothing was timed."];
        }

        if (loadsMatched == loadsMeasured)
        {
            return [];
        }

        return
        [
            FormattableString.Invariant(
                $"{loadsMeasured - loadsMatched} of {loadsMeasured} loads left the world at state hash 0x{loaded:X16} where the save was written at 0x{saved:X16}."),
        ];
    }

    public void Dispose()
    {
        _metrics?.Dispose();
        _savedMetrics.Dispose();
        _log.Dispose();
        File.Delete(_file);
    }

    // The stage a zone belongs to, or none of them where the load opened a zone of its own.
    private static int StageOf(string zone)
    {
        for (var stage = 0; stage < Stages.Length; stage++)
        {
            if (string.Equals(Stages[stage].Zone, zone, StringComparison.Ordinal))
            {
                return stage;
            }
        }

        return -1;
    }

    // The zones and the hash of the world the last measured tick loaded into, read between ticks and never
    // inside one. Idempotent: the report asks for the counts, what was produced and the faults, and whichever
    // comes first takes them.
    private void TakeWhatTheLastLoadRecorded()
    {
        if (_loaded is not { } world)
        {
            return;
        }

        _loaded = null;
        var profiler = world.Profiler;
        for (var record = 0; record < profiler.RecordCount; record++)
        {
            var zone = profiler.GetRecord(record);
            var stage = StageOf(zone.Name);
            if (stage >= 0)
            {
                _stageTimestamps[stage] += zone.Duration;
            }
        }

        _loadsMeasured++;
        LoadedStateHash = world.FinalStateHash();
        if (LoadedStateHash == SavedStateHash)
        {
            _loadsMatched++;
        }
    }

    // autosave-load's own world, built the way that scenario builds it (AutosaveLoad.BuildAndFill), so the
    // save this pass loads is a save of that scenario's world. The world a tick loads into is the same world
    // unfilled, with its profiler capturing, which is where the stages of the load are recorded.
    private World BuildAWorld(CoreLoadModule core, MetricSampler metrics, bool capturing) =>
        new WorldBuilder([core, new AutosaveLoadModule()])
        {
            Seed = new WorldSeed(1),
            Time = _time,
            Log = _log,
            Metrics = metrics,
            Profiler = new Profiler(_time, ZoneCapacity, _threads) { Capturing = capturing },
            Jobs = _jobs,
            ChunkSize = CoreLoadModule.ScenarioChunkSize,
            MaximumLiveEntityIds = core.Entities,
            StartingEntityRows = core.EntitiesPerArchetype,
            StartingEntityCommands = core.ChurnPerTick,

            // The world a tick loads into never ticks: the save carries the trail of the tick it was written
            // at, so one tick's times, one checkpoint and one hash is all the room the builder needs.
            TimedTickCapacity = 1,
            CheckpointInterval = 1,
            HashTickCapacity = 1,
            ChecksStoreAccess = false,
        }.Build();
}
