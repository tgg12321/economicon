// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ replay &lt;replay&gt;</c>: rebuilds the world from a replay file alone, hands it the
/// commands the recording logged, and holds the playback to the state hash of every checkpoint the
/// recording took (design section 6). It leaves no run folder: a playback produces an answer, not a
/// recording of its own. <see cref="Program"/> dispatches to it.
/// </summary>
internal static partial class ReplayCommand
{
    // A playback keeps the latest tick's zones and metric samples alone, as a scenario run does: nothing
    // reads an earlier tick's, and a playback of a million ticks holds no more than one of ten.
    private const int TheLatestTickAlone = 1;

    internal static int Run(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, ModuleCatalog catalog)
    {
        if (!TheCommandLine(options, out var line))
        {
            error.WriteLine($"Usage: {Verbs.Replay.Usage}. Got: econ replay {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        if (!TheFileIn(line.ReplayFile, error, out var replay, out var bundle))
        {
            return ExitCode.UsageError;
        }

        // A recording holds how many defs its run read and never the defs themselves, so the content a
        // playback needs comes from the command line. The packs are read before any world is built: a pack
        // that does not load is the fault, not a playback refused for reading no content. A pack that
        // carries a mod brings its module too, which is the only place a playback of that run can get it.
        var content = NamedPacks.Read(
            line.Packs, $"Cannot play '{line.ReplayFile}' back", catalog, error, SnapshotBounds.DefaultLimit,
            out var playing, out var fingerprint);
        if (content is not { } world)
        {
            return ExitCode.ContentFaults;
        }

        return bundle is null
            ? PlayItBack(replay, line, output, error, time, playing, world, fingerprint)
            : ReproduceTheFailure(bundle, line, output, error, time, playing, world, fingerprint);
    }

    // A replay or the failure bundle of a run comes off a disk, out of a bug report or from another player:
    // which of the two the file is is read off its opening bytes, and a path that is no file, a folder, and
    // bytes that are neither are all wrong with what the command line named, with every message saying which
    // path it was.
    private static bool TheFileIn(
        string path, TextWriter error, out Replay replay, out FailureBundle? bundle)
    {
        try
        {
            using var file = File.OpenRead(path);
            if (FailureBundle.IsABundle(file))
            {
                bundle = FailureBundle.ReadFrom(file, new FailureBundleReadLimits());
                replay = null!;
                return true;
            }

            replay = Replay.ReadFrom(file, new ReplayReadLimits());
            bundle = null;
            return true;
        }
        catch (IOException cannotRead)
        {
            error.WriteLine($"Cannot read '{path}': {cannotRead.Message}");
        }
        catch (UnauthorizedAccessException cannotRead)
        {
            error.WriteLine($"Cannot read '{path}': {cannotRead.Message}");
        }
        catch (ByteFormatException notAReplay)
        {
            error.WriteLine($"Cannot read '{path}': {notAReplay.Message}");
        }

        replay = null!;
        bundle = null;
        return false;
    }

    private static int PlayItBack(
        Replay replay, ReplayOptions line, TextWriter output, TextWriter error, TimeProvider time,
        ModuleCatalog catalog, ScenarioWorldContent content, ContentFingerprint fingerprint)
    {
        using var jobs = new JobScheduler(line.JobThreads ?? JobThreads.Default);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var metrics = new MetricSampler(TheLatestTickAlone);

        // No interval of its own: a plain playback checks the rules as a world of these modules checks them
        // by default, because a replay does not record what the run that wrote it was checking.
        var host = TheHost(time, log, metrics, jobs, checkInterval: null, content, fingerprint);
        var played = TheRunOf(
            () => ReplayedRun.Of(replay, catalog.New, host), line, output, error, catalog, out var refused);
        return played is null ? refused : PlayToTheEnd(replay, played, line, output, error, time, log);
    }

    // Everything a playback is given but the recording itself: one pool of job threads, a log nothing reads,
    // the latest tick's samples alone, how often its world checks its rules, and the content the recorded
    // run read, which the playback is held to def for def.
    private static ReplayWorldHost TheHost(
        TimeProvider time, JsonLinesLog log, MetricSampler metrics, JobScheduler jobs, int? checkInterval,
        ScenarioWorldContent content, ContentFingerprint fingerprint) =>
        new()
        {
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(time, TheLatestTickAlone, jobs.ThreadCount),
            Jobs = jobs,
            CheckInterval = checkInterval,
            Defs = content.Defs,
            Rules = content.Rules,
            Content = fingerprint,
        };

    // What no playback can be built from, said the same way for a replay and for a bundle: a recording of
    // another engine version or another module list, a module the catalog lacks, a snapshot no world of
    // those modules takes, and damage a reader of the head could not see. Null where it was refused, and
    // then <paramref name="exitCode"/> is what the verb leaves the shell.
    private static ReplayedRun? TheRunOf(
        Func<ReplayedRun> build,
        ReplayOptions line,
        TextWriter output,
        TextWriter error,
        ModuleCatalog catalog,
        out int exitCode)
    {
        exitCode = ExitCode.UsageError;
        try
        {
            return build();
        }
        catch (ReplayRecordedElsewhereException refused)
        {
            exitCode = TheRefusalOf(refused, line, output, error);
        }
        catch (InvalidOperationException refused)
        {
            error.WriteLine(
                $"Cannot play '{line.ReplayFile}' back: {refused.Message} It has: {catalog.NamesWithVersions}.");
        }
        catch (WorldLoadException cannotLoad)
        {
            error.WriteLine($"Cannot play '{line.ReplayFile}' back: {cannotLoad.Message}");
        }
        catch (ByteFormatException damaged)
        {
            // Damage a reader of a head cannot see: it does not read inside a chunk, so a command log or a
            // snapshot start that is not what it says is first read where the run is built (T12).
            error.WriteLine($"Cannot play '{line.ReplayFile}' back: {damaged.Message}");
        }

        return null;
    }

    // A replay recorded on something this build is not: refused before the world was built, so no tick of a
    // replay that can mean nothing here ever ran. The message names both values; --json holds them apart as
    // well, so a tool branches on what differs without reading English.
    private static int TheRefusalOf(
        ReplayRecordedElsewhereException refused, ReplayOptions line, TextWriter output, TextWriter error)
    {
        error.WriteLine($"Cannot play '{line.ReplayFile}' back: {refused.Message}");
        if (line.AnswersInJson)
        {
            JsonAnswer.Write(
                output,
                JsonSerializer.Serialize(ReplayRefusal.Of(refused), EconJsonContext.Default.ReplayRefusal));
        }

        // Which packs to load is the playback's to get right, so a refusal over other content is the
        // engine's code; a refusal on the module list or the engine version is the binary's, and the
        // command line asking a build for a recording it cannot play stays a usage error.
        return refused.OverOtherContent ? ExitCode.ReplayOverOtherContent : ExitCode.UsageError;
    }

    private static int PlayToTheEnd(
        Replay replay, ReplayedRun played, ReplayOptions line, TextWriter output, TextWriter error,
        TimeProvider time, JsonLinesLog log)
    {
        // The time the playback took is read here and nowhere in the engine: a simulation assembly reads no
        // clock (.claude/rules/determinism.md), so what a playback costs is the host's measurement.
        var started = time.GetTimestamp();
        try
        {
            played.PlayToTheEnd();
        }
        catch (ReplayStoppedAtAReloadException stopped)
        {
            // Caught before the host boundary below, which an InvalidOperationException would otherwise land
            // in: a playback that stopped at a recorded reload is not a system that threw, so it is said the
            // way every other refusal is said and the tick and both fingerprints are held apart for a tool.
            return TheReloadRefusalOf(stopped, line, output, error);
        }
        catch (Exception failure)
        {
            // The load boundary a host has around a module's code, as a scenario run has around a tick: what
            // a system of the engine or of a mod threw while the replay played back is named with the tick,
            // the system and that system's module, and never a stack trace a shell has to read.
            error.WriteLine(TheErrorOf(played.World, log.System, failure));
            return ExitCode.EngineError;
        }

        var milliseconds = (long)time.GetElapsedTime(started, time.GetTimestamp()).TotalMilliseconds;
        return Answer(replay, played, line, output, milliseconds);
    }

    // A playback that ran into the reload the recording holds: the ticks before it played and their
    // checkpoints matched, so this is not a failed playback but one that has nowhere further to go. Which
    // packs a playback loads cannot mend it either, so it is the engine's code and not a usage error.
    private static int TheReloadRefusalOf(
        ReplayStoppedAtAReloadException stopped, ReplayOptions line, TextWriter output, TextWriter error)
    {
        error.WriteLine($"Cannot play '{line.ReplayFile}' back: {stopped.Message}");
        if (line.AnswersInJson)
        {
            JsonAnswer.Write(
                output,
                JsonSerializer.Serialize(
                    ReplayReloadRefusal.Of(stopped), EconJsonContext.Default.ReplayReloadRefusal));
        }

        return ExitCode.ReplayOverOtherContent;
    }

    private static int Answer(
        Replay replay, ReplayedRun played, ReplayOptions line, TextWriter output, long milliseconds)
    {
        // A recording that holds no checkpoint, which is what a run that failed in its first tick and a file
        // cut off at its command log both leave, has nothing in it to hold a playback to: whatever the
        // playback did, it proved nothing, so it is never a pass.
        var nothingToCompare = replay.Checkpoints.Count == 0;

        // Every checkpoint the recording holds has to have been compared, not only every one the playback
        // reached: a replay whose checkpoints are not the ticks a world of those inputs hashes is one the
        // playback could walk past in silence, and that is not a replay that played back.
        var pass = !nothingToCompare
            && played.FirstDifference is null
            && played.CheckpointsCompared == replay.Checkpoints.Count;
        if (line.AnswersInJson)
        {
            JsonAnswer.Write(
                output,
                JsonSerializer.Serialize(
                    ReplaySummary.Of(replay, played, pass, milliseconds),
                    EconJsonContext.Default.ReplaySummary));
        }
        else
        {
            Say(replay, played, pass, output);
        }

        // Exit 1 is for a replay that ran and differed, so a recording there was nothing to compare in is a
        // fault of the file handed to the verb, not a difference in the playback (goal.md, m2-replays).
        return nothingToCompare ? ExitCode.UsageError : pass ? ExitCode.Ok : ExitCode.ScenarioFailed;
    }

    // The same facts the JSON summary holds, for a person to read. A difference is a result, not an error:
    // it goes to the output, where the hashes a tool was asked for are.
    private static void Say(Replay replay, ReplayedRun played, bool pass, TextWriter output)
    {
        // A recording that begins at a snapshot holds only the ticks from that snapshot on, so the ticks the
        // playback compared are counted from there: the ticks before it are the snapshot, not the recording.
        var start = replay.Snapshot?.Tick ?? 0;
        var ticks = played.Ticks - start;
        var compared = FormattableString.Invariant(
            $"{played.CheckpointsCompared} of {replay.Checkpoints.Count} checkpoints over {ticks} ticks");
        var from = start == 0
            ? string.Empty
            : FormattableString.Invariant($" from a snapshot of tick {start}");
        output.WriteLine($"Played the replay back{from}: {compared}. {(pass ? "Pass" : "Fail")}.");
        if (played.FirstDifference is { } first)
        {
            output.WriteLine(FormattableString.Invariant(
                $"First difference at tick {first.Tick}: recorded {TrailRow.Hex(first.Recorded)}, played {TrailRow.Hex(first.Played)}"));
        }
        else if (replay.Checkpoints.Count == 0)
        {
            output.WriteLine(
                "The recording holds no checkpoint, so there is nothing in it to compare a playback with.");
        }
        else if (!pass)
        {
            output.WriteLine(FormattableString.Invariant(
                $"{replay.Checkpoints.Count - played.CheckpointsCompared} of the recording's checkpoints are at no tick this world hashes."));
        }
        else
        {
            output.WriteLine($"Final hash {TrailRow.Hex(played.LastPlayedHash)}");
        }
    }

    // Which system was running: the one whose ID the world set on the log when it started it, which it
    // leaves there when the system throws, and the module that registered that system.
    private static string TheErrorOf(World world, string system, Exception failure)
    {
        var where = FormattableString.Invariant(
            $"tick {world.Tick} in system '{system}' of module '{ModuleOf(world, system)}'");
        return $"Engine error while playing back at {where}: {failure.Message}";
    }

    private static string ModuleOf(World world, string system)
    {
        for (var order = 0; order < world.SystemCount; order++)
        {
            if (string.Equals(world.GetSystem(order).ToString(), system, StringComparison.Ordinal))
            {
                return world.GetModule(order).ToString();
            }
        }

        // A line written between two ticks belongs to no system, so neither does what failed there.
        return "";
    }

    private static bool TheCommandLine(string[] options, out ReplayOptions line)
    {
        line = new ReplayOptions();
        var rest = options.AsSpan();
        while (rest.Length > 0)
        {
            var took = line.Take(rest);
            if (took == 0)
            {
                return false;
            }

            rest = rest[took..];
        }

        return line.ReplayFile.Length > 0;
    }
}
