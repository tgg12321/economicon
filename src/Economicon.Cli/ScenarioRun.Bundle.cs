// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core;
using Economicon.Persistence;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The failure bundle a run leaves when one of its ticks did not hold (design section 9): everything a
/// reader needs to look at that failure again, in one file beside the report. It is made once, for the
/// run's first failure, out of the replay the run has just written, and the world it carries is
/// re-simulated from the run's own start rather than kept: a run that never fails pays nothing for it.
/// </summary>
internal sealed partial class ScenarioRun
{
    // Nothing is bundled until a tick fails, and the run that held says so with no file.
    private BundledRun _bundle = BundledRun.None;

    // How many worlds this run has played again to bundle a failure: none, or the one the bundle carries.
    private int _reSimulations;

    /// <summary>
    /// The bundle this run left, which a sweep names in its own listing so the world that failed can be
    /// opened without reading every world's report. <see cref="BundledRun.None"/> until a tick fails.
    /// </summary>
    public BundledRun Bundle => _bundle;

    /// <summary>
    /// Writes the bundle of the run's first failure, or leaves the run folder as it is where every tick
    /// held. The replay must already be on its file: the bundle is made out of it.
    /// </summary>
    private void BundleTheFirstFailure()
    {
        if (TheFirstFailure() is not { } failure)
        {
            return;
        }

        // The host's clock, not the world's: a simulation assembly reads no clock, so what bundling costs is
        // the host's measurement of it (.claude/rules/determinism.md).
        var started = _time.GetTimestamp();

        // The replay is read back off the run's own file rather than kept in memory, and read again from the
        // start as the bundle's own copy: a run holds no more because it may fail.
        using var replayFile = TheRunsOwnFile(RunFiles.Replay);
        var replay = Replay.ReadFrom(replayFile, new ReplayReadLimits());
        var lines = TheLastOfTheLog(out var linesInAll);

        // Every tick before the one that failed and not the tick itself: the world the bundle carries is the
        // world the failing tick was handed, and a rule that broke is not broken a second time here. A claim
        // the run never reached names a tick past the ticks the run played, so the run's own count bounds it.
        var snapshot = TheWorldBeforeTheFailure(
            replay, long.Min(failure.Tick, TicksRun), out var played);

        replayFile.Position = 0;
        using var bundleFile = Folder.CreateFile(RunFiles.Bundle);
        FailureBundleWriter.Write(
            bundleFile,
            new FailureBundleContents
            {
                RunId = Folder.RunId,
                Scenario = _scenario.Name.ToString(),
                Failure = failure,
                CheckInterval = _world.CheckInterval,
                TicksRun = TicksRun,
                Replay = replayFile,
                Snapshot = snapshot,
                LogLines = lines,
                LogLineTotal = linesInAll,
                HashTrail = replay.Checkpoints,
                Difference = played.FirstDifference,
            });

        var milliseconds = (long)_time.GetElapsedTime(started, _time.GetTimestamp()).TotalMilliseconds;
        _bundle = new BundledRun(
            RunFiles.Bundle, milliseconds, _reSimulations, played.CheckpointsCompared, played.FirstDifference);
    }

    /// <summary>
    /// The world as it stood before the failing tick, played again from the run's start out of the run's own
    /// replay, with the playback itself to read what it matched on the way.
    /// </summary>
    private WorldSnapshot TheWorldBeforeTheFailure(Replay replay, long ticks, out ReplayedRun played)
    {
        // A world played again to be looked at writes no log and keeps no metrics of its own: what it is for
        // is its state, and the run's own files already say what happened.
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var metrics = new MetricSampler(TheLatestTickAlone);
        var again = ReplayedRun.Of(
            replay,
            _catalog.New,
            new ReplayWorldHost
            {
                Time = _time,
                Log = log,
                Metrics = metrics,
                Profiler = new Profiler(_time, TheLatestTickAlone, _jobs.ThreadCount),
                Jobs = _jobs,

                // The defs the run itself read: a world's systems compute from its content, so a re-run
                // over an empty database would differ from the run at its first tick and say so about the
                // wrong thing.
                Defs = _world.Defs,
                Rules = _world.Rules.Compiled,

                // And the fingerprint of that content, which the playback is refused without: a replay means
                // nothing on content it was not recorded on, and this one was recorded on the run's own. A
                // bundle made without it is refused as recorded elsewhere, so a run over packs could not
                // bundle the failure it had just reported (progress.md, T5).
                Content = Fingerprint,
                CheckInterval = 0,
            });

        _reSimulations++;
        again.PlayTicks(ticks);
        played = again;
        return WorldSnapshot.Of(again.World);
    }

    /// <summary>
    /// The failure the bundle is about: the one on the lowest tick, and on a tie the one the report lists
    /// first, which is a claim before a broken rule and a broken rule before an engine error. Null where
    /// every tick of the run held.
    /// </summary>
    private BundledFailure? TheFirstFailure()
    {
        BundledFailure? first = null;
        foreach (var claim in _claims.All)
        {
            if (!claim.Held)
            {
                first = TheEarlierOf(first, TheFailedClaim(claim));
            }
        }

        foreach (var broken in _brokenRules)
        {
            first = TheEarlierOf(
                first,
                new BundledFailure(
                    BundledFailure.BrokenRule,
                    broken.Tick,
                    broken.Invariant.ToString(),
                    broken.Source.ToString(),
                    broken.Module.ToString(),
                    broken.Message));
        }

        foreach (var error in _errors)
        {
            first = TheEarlierOf(
                first,
                new BundledFailure(
                    BundledFailure.EngineError, error.Tick, "", error.System, error.Module, error.Message));
        }

        return first;
    }

    // Later failures never displace an earlier one, and an equal tick never displaces the kind listed first.
    private static BundledFailure? TheEarlierOf(BundledFailure? first, BundledFailure next) =>
        first is null || next.Tick < first.Tick ? next : first;

    private static BundledFailure TheFailedClaim(JudgedAssertion claim)
    {
        var failed = FailedClaim.Of(claim);
        var said = failed.Actual is null
            ? $"expected {failed.Expected}, and the run never reached that tick"
            : $"expected {failed.Expected}, and the world held {failed.Actual}";
        return new BundledFailure(
            BundledFailure.FailedClaim, failed.Tick, failed.Select, Source: "", Module: "", Message: said);
    }

    // The run's own file while the run still holds it open: the run opened it to write, so a second handle
    // on it has to allow the writing that is already going on.
    private FileStream TheRunsOwnFile(string file) =>
        new(Folder.PathOf(file), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

    /// <summary>
    /// The last log lines of the run, up to the scenario's limit, with how many there were in all: a run of
    /// a million lines is read line by line and only the limit is held (.claude/rules/visibility.md).
    /// </summary>
    private string[] TheLastOfTheLog(out long linesInAll)
    {
        // Both: the log's own thread puts its lines on the stream, and the stream puts its bytes on the file.
        _log.Flush();
        _logFile.Flush();

        var limit = _scenario.Settings.BundleLogLines;
        var ring = new string[limit];
        var read = 0L;
        using var file = TheRunsOwnFile(RunFiles.Log);
        using var lines = new StreamReader(file, Encoding.UTF8);
        while (lines.ReadLine() is { } line)
        {
            if (limit > 0)
            {
                ring[read % limit] = line;
            }

            read++;
        }

        linesInAll = read;
        return TheOldestFirst(ring, read);
    }

    // The ring holds the last lines in the order they were written only once it has wrapped around; before
    // that its own order is theirs.
    private static string[] TheOldestFirst(string[] ring, long read)
    {
        if (read <= ring.Length)
        {
            return ring[..(int)read];
        }

        var kept = new string[ring.Length];
        for (var order = 0; order < kept.Length; order++)
        {
            kept[order] = ring[(int)((read + order) % ring.Length)];
        }

        return kept;
    }
}
