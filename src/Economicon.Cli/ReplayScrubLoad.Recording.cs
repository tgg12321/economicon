// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Economicon.Persistence;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The recording half of the scene's setup: the <c>core-load</c> run that writes the recording and times its
/// own ticks, the recording read back off disk, and the playback the scrub builds out of it. Both the run and
/// the playback are built from one catalog of the engine's own core-load module at the shape's size, so the
/// module list the recording names is the playback's.
/// </summary>
internal sealed partial class ReplayScrubLoad
{
    /// <summary>The ticks the recorded run timed, which its own median is taken from.</summary>
    internal long RecordedTicksTimed => _recordedTicks.Count;

    // The recording, written by the same run the econ run verb writes one with, over the shipped core-load
    // scenario at the shape's own world size and thread count. Hitch capture is off and no trace is written:
    // what this run's median is used for is the plain cost of a core-load tick on these eight threads, read
    // against the playback's, so nothing the goal does not ask for is in it.
    private ScenarioRun TheRecordedRun()
    {
        var file = ScenarioFile.ReadFrom(EngineSuite.ShippedCoreLoadScenario);
        var scenario = file with
        {
            Ticks = _shape.RecordingTicks,
            Settings = file.Settings with
            {
                MaximumEntities = _shape.Entities,
                WorkerThreads = _shape.Threads,
            },
        };
        var run = ScenarioRun.Start(
            scenario,
            _catalog,
            RunFolder.New(_runs.Path, TimeProvider.System),
            TimeProvider.System,
            _jobs,
            writesTrace: false,
            capturesHitches: false);
        try
        {
            this.RecordEveryTickOf(run);
            return run;
        }
        catch
        {
            run.Dispose();
            throw;
        }
    }

    // Every tick of the recording, each timed on the wall clock the bench times a tick by
    // (ScenarioMeasurement). The world's fill ticks and core-load's own warm-up are left out: they are the
    // world's setup and not a tick at the size it churns at.
    private void RecordEveryTickOf(ScenarioRun run)
    {
        var untimed = TheFillTicks() + int.Min(WarmUpTicksOfTheRecording, _shape.RecordingTicks / 2);
        for (var tick = 0; tick < _shape.RecordingTicks; tick++)
        {
            var at = Stopwatch.GetTimestamp();
            var advanced = run.AdvanceTick();
            var took = Stopwatch.GetTimestamp() - at;
            if (!advanced)
            {
                throw new InvalidOperationException(
                    "A tick of the recorded run did not advance: "
                    + string.Join("; ", run.Errors.Select(error => error.Message)));
            }

            if (tick >= untimed)
            {
                _recordedTicks.Add(ScenarioMeasurement.Nanoseconds(took, Stopwatch.Frequency));
            }
        }
    }

    // The ticks the world spends reaching the size it churns at, each spawning one churn's worth and removing
    // none (CoreLoadModule.FillTicks).
    private int TheFillTicks() => _shape.Entities / _shape.ChurnPerTick;

    // The recording as the run left it on disk. The run still holds the file open for writing, so it is
    // opened for sharing rather than through File.OpenRead, as the engine suite's replay scenario opens it.
    private Replay TheRecordingItWrote()
    {
        // Flushed and not finished: every command and checkpoint of every tick reaches the file, while the run
        // keeps its report open so its own numbers stay readable.
        _recordedRun.FlushTheReplay();

        using var file = new FileStream(
            _recordedRun.Folder.PathOf(RunFiles.Replay),
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite);
        _replayBytes = file.Length;
        return Replay.ReadFrom(file, new ReplayReadLimits());
    }

    // The playback the scrub builds, and builds again for a jump behind where it stands. It runs on the
    // scene's own pool of eight - the pool the recorded run ticked on - so the two tick medians of one pass
    // are of the same threads. Called on the scrub's own thread.
    private ReplayedRun ThePlaybackOf(Replay replay)
    {
        // A sampler of its own for every world: a world registers its series into the sampler it is given and
        // a sampler takes the series of one world alone. They are disposed with the scene, once the scrub's
        // thread has been joined.
        var metrics = new MetricSampler(SamplesKept);
        lock (_playbackMetrics)
        {
            _playbackMetrics.Add(metrics);
        }

        return ReplayedRun.Of(
            replay,
            _catalog.New,
            new ReplayWorldHost
            {
                Time = TimeProvider.System,
                Log = _log,
                Metrics = metrics,
                Profiler = new Profiler(TimeProvider.System, SamplesKept, _shape.Threads),
                Jobs = _jobs,
            });
    }

    // The catalog the recording and the playback are both built from: the engine's own core-load module at the
    // shape's size. Its ID and version are the module's own whatever its size, so the recording's module list
    // is the playback's and a smaller world replays exactly as the full one does.
    private ModuleCatalog TheCatalogOfTheShape() =>
        new(() => new CoreLoadModule(_shape.Entities, _shape.ChurnPerTick, _shape.FieldRows));
}
