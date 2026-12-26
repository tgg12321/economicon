// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The suite's scenario over the replay path, <c>engine:core-load-replay</c>: the recording
/// <c>engine:core-load-run-report</c> wrote earlier in the same pass, read back and played tick by tick in
/// the same process, on the same pool of eight. Its median is held to a tenth over the run that recorded it,
/// so what a replay costs a tick is a number of one machine and one pass (goal.md, <c>Performance</c>).
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The name of the scenario.</summary>
    public const string CoreLoadReplayName = $"{Name}:core-load-replay";

    // The goal's budget for a replay: its median at most a tenth over the median of the run that recorded
    // it, measured earlier in the same pass (goal.md, *Performance*).
    private const int ATenthOverTheRecordedRun = 110;

    // The report's names for what a pass of the playback did beside its times. Reading the recording and
    // building its world are the pass's setup and so outside its tick times, which is why they are counted
    // here: the recorded run's own world build is likewise outside its tick times, so the two medians the
    // ratio is taken of count the same work (goal.md, *Performance*, "How it is measured").
    private const string TicksPlayedCountName = "ticksPlayed";
    private const string CheckpointsComparedCountName = "checkpointsCompared";
    private const string ReplayBytesCountName = "replayBytes";
    private const string ReplayReadNanosecondsCountName = "replayReadNanoseconds";
    private const string WorldBuiltNanosecondsCountName = "worldBuiltNanoseconds";

    private ReplayedRun? _replayed;
    private WorkerBytes? _replayWorkers;
    private JsonLinesLog? _replayLog;
    private MetricSampler? _replayMetrics;
    private long _replayBytes;
    private long _replayReadNanoseconds;
    private long _replayWorldBuiltNanoseconds;

    /// <summary>
    /// How many ticks the latest pass of <c>core-load-replay</c> played back, warm-up and measured, less the
    /// fill ticks its start played; none until it has run.
    /// </summary>
    public long CoreLoadReplayTicksPlayed => (_replayed?.World.Tick ?? CoreLoadFillTicks) - CoreLoadFillTicks;

    /// <summary>
    /// How many of the recording's checkpoints the latest pass held its own hashes against; none until it
    /// has run. Every tick of the recording is checkpointed, its fill ticks included, so a pass that played
    /// fewer than it ticked walked past a checkpoint without comparing it.
    /// </summary>
    public long CoreLoadReplayCheckpointsCompared => _replayed?.CheckpointsCompared ?? 0;

    // The scenario as the suite hands it over, right after the run that records what it plays. Its budget,
    // warm-up and measured ticks are that run's, so the two medians of one pass are over the same ticks of
    // the same world and differ in the recording and the playback alone.
    private BenchmarkScenario CoreLoadReplayScenario() =>
        new(CoreLoadReplayName, CoreLoadWarmUpTicks, CoreLoadMeasuredTicks, CoreLoadBudget, StartCoreLoadReplay)
        {
            ParallelWork = CoreLoadWork,
            MedianLimit = new(CoreLoadRunReportName, ATenthOverTheRecordedRun),
            Systems = () => SystemTimesOf(_replayed?.World),
            AllocatedOnOtherThreads = () => _replayWorkers?.Read() ?? 0,
            StateHashes = () => StateHashesOf(_replayed?.World),
            Counts = CoreLoadReplayCounts,
        };

    private Dictionary<string, long> CoreLoadReplayCounts() =>
        new(StringComparer.Ordinal)
        {
            [TicksPlayedCountName] = CoreLoadReplayTicksPlayed,
            [CheckpointsComparedCountName] = CoreLoadReplayCheckpointsCompared,
            [ReplayBytesCountName] = _replayBytes,
            [ReplayReadNanosecondsCountName] = _replayReadNanoseconds,
            [WorldBuiltNanosecondsCountName] = _replayWorldBuiltNanoseconds,
        };

    // The recording the pass plays: the run core-load-run-report left in this process when it was measured
    // earlier in the same pass, or one this pass records itself when nothing else has been measured here. A
    // suite run measures every scenario in a child of its own, so a scenario that could only play back what
    // another left in its process could not be measured at all; recording it here is the recorded run's own
    // setup, done over the same ticks, and so no tick this pass measures
    // (work/speed-test-isolation/progress.md, T9).
    private ScenarioRun TheRecordedRunToPlay(TimeProvider time)
    {
        if (_runReport is { } measuredEarlier)
        {
            return measuredEarlier;
        }

        var record = StartCoreLoadRunReport(time);
        for (var tick = 0; tick < CoreLoadWarmUpTicks + CoreLoadMeasuredTicks; tick++)
        {
            record(tick);
        }

        return _runReport!;
    }

    // A pass of its own for every start, as the suite's other world scenarios have: the recording is read
    // and its world rebuilt and filled here, which is the pass's setup and no tick it measures.
    private Action<long> StartCoreLoadReplay(TimeProvider time)
    {
        var recorded = TheRecordedRunToPlay(time);

        // Flushed and not finished: every command and checkpoint of every tick the run advanced reaches the
        // file, while the run keeps its report open so its own numbers stay readable after this pass.
        recorded.FlushTheReplay();

        var opened = time.GetTimestamp();
        var replay = TheRecordingOf(recorded);
        _replayReadNanoseconds = NanosecondsSince(opened, time);

        var building = time.GetTimestamp();
        var played = TheReplayedRunOf(replay, time);
        _replayWorldBuiltNanoseconds = NanosecondsSince(building, time);

        // The fill ticks are the world's setup in the recording, so they are the playback's setup here: the
        // ticks this pass times are the recorded run's own warm-up and measured ticks.
        played.PlayTo(CoreLoadFillTicks - 1);
        _replayed = played;

        // One reading of the pool for every pass, made after the fill ticks, so the threads it meets are the
        // threads that will run the measured ticks, as the recorded run's reading is.
        _replayWorkers = new WorkerBytes(_coreLoadJobs, CoreLoadThreads);

        return _ => PlayedOrThrew(played);
    }

    // The recording as the run left it on disk. The run still holds the file open for writing, so it is
    // opened for sharing rather than through File.OpenRead, which the verb uses on a run that has ended.
    private Replay TheRecordingOf(ScenarioRun recorded)
    {
        using var file = new FileStream(
            recorded.Folder.PathOf(RunFiles.Replay),
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite);
        _replayBytes = file.Length;

        return Replay.ReadFrom(file, new ReplayReadLimits());
    }

    // The playback, on the suite's own pool rather than one of its own, so it measures the same eight
    // threads every core-load scenario of a pass does (goal.md, *Performance*).
    private ReplayedRun TheReplayedRunOf(Replay replay, TimeProvider time)
    {
        var metrics = new MetricSampler(RingCapacity);
        var log = new JsonLinesLog(Stream.Null, WorldId, LogLevel.Information);

        // A pass of its own for every start, as the suite's other scenarios have: the sampler holds its
        // meters and the log its thread until they are disposed, so the pass before this one goes now and
        // the last one on dispose.
        _replayMetrics?.Dispose();
        _replayLog?.Dispose();
        _replayMetrics = metrics;
        _replayLog = log;

        return ReplayedRun.Of(
            replay,
            ModuleCatalog.OfTheEngine.New,
            new ReplayWorldHost
            {
                Time = time,
                Log = log,
                Metrics = metrics,
                Profiler = new Profiler(time, RingCapacity, CoreLoadThreads),
                Jobs = _coreLoadJobs,
            });
    }

    // One tick of the playback, compared against the recording's checkpoint for it. A tick whose hashes
    // differ is a replay that did not replay the run, which the pass would otherwise measure as ticks that
    // played nothing, since a playback stops at the first difference.
    private static void PlayedOrThrew(ReplayedRun played)
    {
        played.PlayTo(played.World.Tick);
        if (played.FirstDifference is { } difference)
        {
            var hashes = FormattableString.Invariant(
                $"played 0x{difference.Played:X16}, recorded 0x{difference.Recorded:X16}");
            throw new InvalidOperationException(FormattableString.Invariant(
                $"The playback differs from the recording at tick {difference.Tick}: {hashes}."));
        }
    }

    private static long NanosecondsSince(long timestamp, TimeProvider time) =>
        ScenarioMeasurement.Nanoseconds(time.GetTimestamp() - timestamp, time.TimestampFrequency);

    private void DisposeCoreLoadReplay()
    {
        _replayMetrics?.Dispose();
        _replayLog?.Dispose();
    }
}
