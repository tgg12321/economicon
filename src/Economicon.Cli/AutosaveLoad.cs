// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// One run of <c>autosave-load</c>: <c>core-load</c>'s world beside the large slow-changing grid, with an
/// autosave every so many ticks whose copy is taken inside the tick it belongs to, and the compressing and
/// writing on a thread of <c>econ</c>'s own (work/m2-snapshots/goal.md, <c>autosave-load</c>). It keeps what
/// each save cost, what the run's state hash was at each save's tick, and the garbage collections over the
/// measured ticks, all of which the benchmark report reads after the pass.
/// </summary>
/// <remarks>
/// The autosaves of the warm-up ticks go to one stream of their own and are not reported: they are what
/// brings the pooled copies, the compressor and the destination to the shape a measured save meets, so the
/// first measured save costs what the last one does (progress.md, T7).
/// </remarks>
public sealed class AutosaveLoad : IDisposable
{
    // The count the no-collection budget is judged on, by this name in the report as well.
    private const string CollectionsOfGeneration2 = "collectionsOfGeneration2";

    private readonly TimeProvider _time;
    private readonly AutosaveSaving _saving;
    private readonly AutosaveLoadRun _run;
    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics;
    private readonly SnapshotWriteThread _saves;
    private readonly Stream _warmUpSaveStream;
    private readonly Stream[] _saveStreams;
    private readonly long[] _saveTickTimestamps;
    private readonly long[] _saveTicks;
    private readonly ulong[] _saveStateHashes;
    private readonly int _warmUpSaveCount;

    private int _warmUpSavesTaken;
    private int _savesTaken;
    private int _collectionsOfGeneration0;
    private int _collectionsOfGeneration1;
    private int _collectionsOfGeneration2;
    private long _collectionPauseTicks;
    private long _gridHashCount;

    /// <summary>
    /// Builds the run's world, fills it, and starts the thread its saves are written on.
    /// <paramref name="jobs"/> is the pool the tick splits its work over and stays the caller's to dispose;
    /// <paramref name="saveTo"/> is asked for one stream for every measured save and one more for the
    /// warm-up's.
    /// </summary>
    /// <exception cref="ArgumentNullException">Anything handed in is none.</exception>
    /// <exception cref="ArgumentException">
    /// The measured ticks are not a whole number of autosaves, so the run would not take the saves it says.
    /// </exception>
    public AutosaveLoad(
        TimeProvider time, JobScheduler jobs, AutosaveLoadRun run, AutosaveSaving saving, Func<Stream> saveTo)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(saving);
        ArgumentNullException.ThrowIfNull(saveTo);
        if (run.MeasuredTicks % saving.EveryTicks != 0)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"{run.MeasuredTicks} measured ticks are not a whole number of autosaves of every {saving.EveryTicks} ticks, so the run would take a save the report could not pair with a tick."),
                nameof(run));
        }

        _time = time;
        _run = run;
        _saving = saving;
        var saveCount = run.MeasuredTicks / saving.EveryTicks;
        _warmUpSaveCount = run.WarmUpTicks / saving.EveryTicks;
        _saveStreams = new Stream[saveCount];
        for (var save = 0; save < saveCount; save++)
        {
            _saveStreams[save] = saveTo();
        }

        _warmUpSaveStream = saveTo();
        _saveTickTimestamps = new long[saveCount];
        _saveTicks = new long[saveCount];
        _saveStateHashes = new ulong[saveCount];

        // To nowhere, as every world scenario's log goes: a tick pays for writing each line and not for a disk.
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        _metrics = new MetricSampler(capacity: 8);
        World = BuildAndFill(jobs);
        Workers = new WorkerBytes(jobs, run.Threads);

        // After the fill, so every pooled copy takes its buffers from the world at the size the measured
        // ticks hold it at and no save has to grow one (progress.md, T7).
        _saves = new SnapshotWriteThread(
            World, saving.PooledCopies, saving.ChunkSizeBytes, time, _warmUpSaveCount + saveCount);
    }

    /// <summary>The world the run ticks.</summary>
    public World World { get; }

    /// <summary>The bytes the pool's worker threads have allocated, for the zero-byte rule.</summary>
    public WorkerBytes Workers { get; }

    /// <summary>
    /// The saves the run has asked for and the writer took, the warm-up's among them. A save refused is not
    /// one of them.
    /// </summary>
    public long SavesTaken => _warmUpSavesTaken + _savesTaken;

    /// <summary>
    /// The saves the thread they are written on has written in full, which a caller may wait to catch up
    /// with <see cref="SavesTaken"/>. Read by any thread.
    /// </summary>
    public long SavesWritten => _saves.Writer.SavesWritten;

    /// <summary>One tick of the run, with the autosave's copy inside the tick it belongs to.</summary>
    public void RunTick(long tick)
    {
        if (tick == _run.WarmUpTicks)
        {
            StartCountingWhatTheMeasuredTicksCost();
        }

        if (!IsASaveTick(tick))
        {
            World.Advance();
        }
        else if (tick < _run.WarmUpTicks)
        {
            World.Advance();

            // A refused save is counted by the writer and reported as a fault; the count of those taken is
            // what pairs a save with the cost the writing thread kept for it.
            if (_saves.Writer.TrySave(_warmUpSaveStream))
            {
                _warmUpSavesTaken++;
            }
        }
        else
        {
            TakeTheMeasuredSave();
        }

        if (tick == _run.WarmUpTicks + _run.MeasuredTicks - 1)
        {
            StopCountingWhatTheMeasuredTicksCost();
        }
    }

    /// <summary>
    /// Every save of the measured ticks, in the order they were taken, once the thread they are written on
    /// has written them. Read after the pass, so the wait costs the measured ticks nothing.
    /// </summary>
    public IReadOnlyList<ScenarioSave> Saves()
    {
        WaitForTheSavesToBeWritten();
        // Only the saves whose cost the writing thread really kept: a save refused was never written, and a
        // run stopped while one was in flight has one fewer.
        var written = Math.Min(_savesTaken, _saves.SavesRecorded - _warmUpSavesTaken);
        var saves = new List<ScenarioSave>(written);
        for (var save = 0; save < written; save++)
        {
            // The warm-up's saves were written first, so the measured ones start after them on the thread.
            var cost = _saves.GetSave(_warmUpSavesTaken + save);
            saves.Add(new ScenarioSave(
                _saveTicks[save],
                _saveTickTimestamps[save],
                cost.Timestamps,
                cost.UncompressedBytes,
                _saveStreams[save].Length,
                cost.AllocatedBytes));
        }

        return saves;
    }

    /// <summary>
    /// What the run found wrong with its own saves: a save refused or missing, and a save that threw on the
    /// thread it was written on, which no other thread would see. Nothing when the run did what it says. The
    /// collections of its measured ticks are not judged here: their counters are the whole process's, so only
    /// a host whose process runs nothing else can judge them (<see cref="CollectionBudgetFaults"/>).
    /// </summary>
    public IReadOnlyList<string> Faults()
    {
        WaitForTheSavesToBeWritten();
        var faults = new List<string>();
        if (_saves.Writer.SavesRefused > 0)
        {
            faults.Add(FormattableString.Invariant(
                $"{_saves.Writer.SavesRefused} autosaves were refused because every pooled copy was still being written, so the run saved less than it says."));
        }

        var expected = _warmUpSaveCount + (_run.MeasuredTicks / _saving.EveryTicks);
        if (_saves.Writer.SavesWritten != expected)
        {
            faults.Add(FormattableString.Invariant(
                $"{_saves.Writer.SavesWritten} of {expected} autosaves were written."));
        }

        if (_saves.Failure is { } threw)
        {
            faults.Add($"an autosave threw {threw.GetType().Name} on the thread it was written on: '{threw.Message}'.");
        }

        return faults;
    }

    /// <summary>
    /// The whole numbers the run leaves behind: the entities it ends at, how often the large grid was hashed
    /// over the measured ticks, how far the last save got, the saves written and refused, and the garbage
    /// collections of the measured ticks with the total they paused for.
    /// </summary>
    public IReadOnlyDictionary<string, long> Counts()
    {
        WaitForTheSavesToBeWritten();
        var progress = _saves.Writer.Progress;
        return new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["liveEntityCount"] = World.Entities.LiveCount,
            ["largeGridHashCount"] = _run.Grid.Grid.HashCount - _gridHashCount,
            ["saveProgressDoneBytes"] = progress.DoneBytes,
            ["saveProgressTotalBytes"] = progress.TotalBytes,
            ["savesWritten"] = _saves.Writer.SavesWritten,
            ["savesRefused"] = _saves.Writer.SavesRefused,
            ["collectionsOfGeneration0"] = _collectionsOfGeneration0,
            ["collectionsOfGeneration1"] = _collectionsOfGeneration1,
            [CollectionsOfGeneration2] = _collectionsOfGeneration2,
            ["collectionPauseNanoseconds"] = _collectionPauseTicks * TimeSpan.NanosecondsPerTick,
        };
    }

    /// <summary>
    /// The no-collection budget judged on a run's <paramref name="counts"/>: a fault for any garbage
    /// collection of the oldest generation in the measured ticks, which the scenario's budget allows none of.
    /// <c>econ bench</c> judges it, where the process runs nothing but the suite; a run inside another host
    /// would be judged on every other thread's collections too (work/m2-snapshots/questions.md, Q2).
    /// </summary>
    public static IReadOnlyList<string> CollectionBudgetFaults(IReadOnlyDictionary<string, long> counts)
    {
        ArgumentNullException.ThrowIfNull(counts);
        var collections = counts[CollectionsOfGeneration2];
        return collections > 0
            ? [FormattableString.Invariant(
                $"the measured ticks saw {collections} garbage collections of generation 2, where the budget allows none.")]
            : [];
    }

    /// <summary>The world's state hash at the tick the <paramref name="save"/>th measured save was taken.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The run took no such save.</exception>
    public ulong StateHashAtSave(int save)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(save);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(save, _savesTaken);
        return _saveStateHashes[save];
    }

    /// <summary>
    /// Reads a save of this run back under the limits it was given, for a caller whose streams keep their
    /// bytes. Read after the pass: the stream of a save still being written holds part of it.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="from"/> is none.</exception>
    public SavedWorld ReadBack(Stream from)
    {
        WaitForTheSavesToBeWritten();
        return SavedWorld.ReadFrom(from, _saving.MaxChunkBytes, _saving.MaxUncompressedBytes);
    }

    /// <summary>
    /// The stream the <paramref name="save"/>th measured save was written to, for a caller that reads it
    /// back.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The run took no such save.</exception>
    public Stream SaveStream(int save)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(save);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(save, _saveStreams.Length);
        return _saveStreams[save];
    }

    /// <summary>Ends the saving thread once what was asked for is written, then the run's own parts.</summary>
    public void Dispose()
    {
        _saves.Dispose();
        _metrics.Dispose();
        _log.Dispose();
        _warmUpSaveStream.Dispose();
        foreach (var save in _saveStreams)
        {
            save.Dispose();
        }
    }

    // The copy goes inside the tick, so what the tick cost is the advance and the copy together, which is
    // what this scenario promises stays under a frame and a half (goal.md, Performance).
    private void TakeTheMeasuredSave()
    {
        var save = _savesTaken;
        var started = _time.GetTimestamp();
        World.Advance();
        var taken = _saves.Writer.TrySave(_saveStreams[save]);
        _saveTickTimestamps[save] = _time.GetTimestamp() - started;

        // Read after the advance, so it is the hash of the tick the copy was taken at. Neither call
        // allocates, which is what the zero-byte rule on a save tick rests on.
        _saveTicks[save] = World.Tick;
        _saveStateHashes[save] = World.FinalStateHash();

        // A refused save took no copy and gets no stream of its own: the next save takes this one, and the
        // writer counts the refusal for Faults to report.
        if (taken)
        {
            _savesTaken = save + 1;
        }
    }

    // Every so many ticks of the run, counting the warm-up's own ticks from its own start: the warm-up then
    // takes a save of its own before the first measured one.
    private bool IsASaveTick(long tick)
    {
        var ofItsOwnRun = tick < _run.WarmUpTicks ? tick + 1 : tick - _run.WarmUpTicks + 1;
        return ofItsOwnRun % _saving.EveryTicks == 0;
    }

    private void StartCountingWhatTheMeasuredTicksCost()
    {
        _gridHashCount = _run.Grid.Grid.HashCount;
        _collectionsOfGeneration0 = GC.CollectionCount(0);
        _collectionsOfGeneration1 = GC.CollectionCount(1);
        _collectionsOfGeneration2 = GC.CollectionCount(2);
        _collectionPauseTicks = GC.GetTotalPauseDuration().Ticks;
    }

    private void StopCountingWhatTheMeasuredTicksCost()
    {
        _collectionsOfGeneration0 = GC.CollectionCount(0) - _collectionsOfGeneration0;
        _collectionsOfGeneration1 = GC.CollectionCount(1) - _collectionsOfGeneration1;
        _collectionsOfGeneration2 = GC.CollectionCount(2) - _collectionsOfGeneration2;
        _collectionPauseTicks = GC.GetTotalPauseDuration().Ticks - _collectionPauseTicks;
    }

    // The thread writes the saves already asked for and then ends, which is how a host waits for them.
    private void WaitForTheSavesToBeWritten() => _saves.WaitForTheSavesAskedFor();

    private World BuildAndFill(JobScheduler jobs)
    {
        var world = new WorldBuilder([_run.Core, _run.Grid])
        {
            Seed = new WorldSeed(1),
            Time = _time,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(_time, capacity: 8, _run.Threads),
            Jobs = jobs,
            ChunkSize = _run.ChunkSize,
            MaximumLiveEntityIds = _run.Core.Entities,
            StartingEntityRows = _run.Core.EntitiesPerArchetype,
            StartingEntityCommands = _run.Core.ChurnPerTick,
            TimedTickCapacity = _run.MeasuredTicks,

            // Every store hashed every tick, as core-load's world is: the large grid is hashed once, after
            // the fill, because no system of its module declares a write to it (AutosaveLoadModule).
            CheckpointInterval = 1,
            HashTickCapacity = 1,

            // A pass measures the tick players get, which leaves out the check on which stores a system
            // touches and the per-store hash of a tick no checkpoint falls on (EngineSuite). Every tick here
            // is a checkpoint, so the cadence changes no hash this run saves and restores.
            ChecksStoreAccess = false,
            HashesEveryStoreEveryTick = false,
        }.Build();
        for (var fill = 0; fill < _run.Core.FillTicks; fill++)
        {
            world.Advance();
        }

        return world;
    }
}
