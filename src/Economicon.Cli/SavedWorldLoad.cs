// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// One pass of <c>save-load</c> or of <c>save-remap</c>: one save of <c>autosave-load</c>'s world written to a
/// file before the first tick, and that save loaded into a world built fresh for every tick - read,
/// decompress, check, remap and restore (goal.md, <c>How it is measured</c>, the load budget). The world the
/// save is of, its fill and the writing of the file are done here, outside the timing, and the empty world a
/// tick loads into is built between ticks, so what a tick costs is the load alone.
///
/// Given content (<see cref="SaveRemapContent"/>) the pass is the remap one: the save is written by a run
/// built on one pack list and read back by a run built on another, so every content reference the world holds
/// comes off the file on a dense ID this run does not use and the remap stage has to rewrite all of them.
/// Without it the pass is <c>save-load</c>'s, whose worlds hold no content at all and whose remap stage finds
/// nothing to do.
/// </summary>
internal sealed partial class SavedWorldLoad : IDisposable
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
    private readonly SaveRemapContent? _content;
    private readonly JsonLinesLog _log;
    private readonly MetricSampler _savedMetrics;
    private readonly string _file;
    private readonly long[] _stageTimestamps = new long[Stages.Length];

    private MetricSampler? _metrics;
    private World? _into;
    private TableStore? _intoReferences;
    private World? _loaded;
    private TableStore? _loadedReferences;
    private long _buildTimestamps;
    private long _worldsBuilt;
    private long _loadsMeasured;
    private long _loadsMatched;
    private long _referencesNotOnThisRun;
    private long _allocatedBytes;
    private long _collectionsOfGeneration0;
    private long _collectionsOfGeneration1;
    private long _collectionsOfGeneration2;

    /// <summary>
    /// Builds and fills the world, then writes one save of it to a file of its own.
    /// <paramref name="jobs"/> is the pool the fill splits its work over and stays the caller's to dispose;
    /// <paramref name="warmUpTicks"/> is how many of the pass's loads are warm-ups, whose stages, bytes and
    /// collections are nobody's; <paramref name="content"/> is the two pack lists the remap pass saves and
    /// loads over, or none for a pass of worlds that hold no content.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="time"/> or <paramref name="jobs"/> is none.</exception>
    public SavedWorldLoad(
        TimeProvider time, JobScheduler jobs, int threads, int warmUpTicks, SaveRemapContent? content = null)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(jobs);
        _time = time;
        _jobs = jobs;
        _threads = threads;
        _warmUpTicks = warmUpTicks;
        _content = content;

        // To nowhere, as every world scenario's log goes (AutosaveLoad), and one this pass's worlds share:
        // the world a tick loads into is built and dropped a tick, and none of them writes a line of its own.
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        _savedMetrics = new MetricSampler(capacity: 8);
        var core = new CoreLoadModule();
        var references = ReferencesOfThePass();
        var saved = BuildAWorld(
            core, _savedMetrics, capturing: false, references, content?.Saved ?? DefDatabase.None());
        for (var fill = 0; fill < core.FillTicks; fill++)
        {
            saved.Advance();
        }

        // The saving run's own numbering, which is the numbering the save file carries: the whole point of
        // the pass is that this run's numbering is not the one the load comes out on.
        if (content is not null)
        {
            SaveRemapContent.FillTheReferences(references!.References, content.SavedReferences);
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
        var references = ReferencesOfThePass();
        var building = _time.GetTimestamp();
        var world = BuildAWorld(
            new CoreLoadModule(), metrics, capturing: true, references,
            _content?.Loading ?? DefDatabase.None());
        var built = _time.GetTimestamp() - building;
        _metrics = metrics;
        _into = world;

        // Left at ContentRef.None, which is the zero bytes a new column starts out as: a reference this run
        // numbers is a reference the load wrote and remapped, and not one the world was born holding.
        _intoReferences = references?.References;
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
        _loadedReferences = _intoReferences;
    }

    /// <summary>
    /// What the pass's measured loads cost, stage by stage, beside the write and the world builds they were
    /// not charged for, and whether each of them came out as a load of that save should.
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
            ["loadAllocatedBytes"] = _allocatedBytes,
            ["collectionsOfGeneration0"] = _collectionsOfGeneration0,
            ["collectionsOfGeneration1"] = _collectionsOfGeneration1,
            ["collectionsOfGeneration2"] = _collectionsOfGeneration2,
        };
        if (_content is null)
        {
            counts["loadsWhoseStateHashMatched"] = _loadsMatched;
        }
        else
        {
            // What the remap pass asks of a load instead of a hash: the saving run and this one number the
            // same content differently by design, so the two hashes cannot agree and the references
            // themselves are what says the load came out right.
            counts["loadsWhoseReferencesCameBackOnThisRun"] = _loadsMatched;
            counts["referencesNotOnThisRunsNumbering"] = _referencesNotOnThisRun;
            counts["referencesRemapped"] = _loadsMeasured * SaveRemapContent.References;
        }

        for (var stage = 0; stage < Stages.Length; stage++)
        {
            counts[Stages[stage].Count] = ScenarioMeasurement.Nanoseconds(_stageTimestamps[stage], frequency);
        }

        return counts;
    }

    /// <summary>
    /// The save the pass loaded and where its loads left the world: a reader of the report sees both hashes
    /// and not only that they agreed, or, for the remap pass, how many of its references came back on this
    /// run's numbering.
    /// </summary>
    public string WhatItLoaded()
    {
        this.TakeWhatTheLastLoadRecorded();
        if (_content is not null)
        {
            return FormattableString.Invariant(
                $"loaded {SaveBytes} bytes {_loadsMeasured} times, {_loadsMatched} of them with all {SaveRemapContent.References} references on this run's numbering, {_referencesNotOnThisRun} of them not, from a save written at tick {SavedTick} over another pack list");
        }

        return FormattableString.Invariant(
            $"loaded {SaveBytes} bytes {_loadsMeasured} times, {_loadsMatched} of them to state hash 0x{LoadedStateHash:X16} at tick {SavedTick}, saved at 0x{SavedStateHash:X16}");
    }

    /// <summary>Whether every measured load came out as a load of that save should.</summary>
    public IReadOnlyList<string> Faults()
    {
        this.TakeWhatTheLastLoadRecorded();
        return _content is null
            ? StateHashFaults(_loadsMeasured, _loadsMatched, SavedStateHash, LoadedStateHash)
            : RemapFaults(_loadsMeasured, _loadsMatched, _referencesNotOnThisRun);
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

    // The module that holds the pass's content references, or none for a pass of worlds that hold no content.
    // One per world: the store belongs to the world it was registered in, and the pass builds a world a tick.
    private SaveRemapModule? ReferencesOfThePass() => _content is null ? null : new SaveRemapModule();

    // The zones and what the last measured tick loaded, read between ticks and never inside one. Idempotent:
    // the report asks for the counts, what was produced and the faults, and whichever comes first takes them.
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
        if (this.TheLoadCameOutRight())
        {
            _loadsMatched++;
        }
    }

    // What a load of this pass's save has to come out as: the state hash the save was written at, or, where
    // the save was written over another pack list, every content reference on this run's numbering.
    private bool TheLoadCameOutRight()
    {
        if (_content is null)
        {
            return LoadedStateHash == SavedStateHash;
        }

        var wrong = SaveRemapContent.ReferencesNotOn(_loadedReferences!, _content.LoadingReferences);
        _referencesNotOnThisRun += wrong;
        return wrong == 0;
    }

    // autosave-load's own world, built the way that scenario builds it (AutosaveLoad.BuildAndFill), so the
    // save this pass loads is a save of that scenario's world. The world a tick loads into is the same world
    // unfilled, with its profiler capturing, which is where the stages of the load are recorded. The remap
    // pass adds the module its references sit in and the defs they point into - the saving run's numbering for
    // the world the save is of and the loading run's for the world a tick loads into, which is the whole of
    // what the remap stage has to rewrite. Without it the world is built on no content at all, which is the
    // database WorldBuilder defaults to.
    private World BuildAWorld(
        CoreLoadModule core,
        MetricSampler metrics,
        bool capturing,
        SaveRemapModule? references,
        DefDatabase defs) =>
        new WorldBuilder(
            references is null
                ? [core, new AutosaveLoadModule()]
                : [core, new AutosaveLoadModule(), references])
        {
            Seed = new WorldSeed(1),
            Time = _time,
            Log = _log,
            Metrics = metrics,
            Defs = defs,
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
