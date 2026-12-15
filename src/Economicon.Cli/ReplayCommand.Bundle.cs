// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ replay &lt;bundle&gt;</c>: handed the failure bundle a failed run left, it plays that run
/// again and says whether the same failure came back (design section 9).
/// </summary>
/// <remarks>
/// The playback starts where the run started, not at the world the bundle carries: the bundle's replay holds
/// the commands of every tick the run played, and a run played from its own start is the run again, while the
/// snapshot is of one tick and is there to be looked at. The run's check interval travels in the bundle
/// because a replay does not record it, and a playback that checks the rules on other ticks breaks another
/// rule or none.
/// </remarks>
internal static partial class ReplayCommand
{
    private static int ReproduceTheFailure(
        FailureBundle bundle, ReplayOptions line, TextWriter output, TextWriter error, TimeProvider time,
        ModuleCatalog catalog)
    {
        using var jobs = new JobScheduler(line.JobThreads ?? JobThreads.Default);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var metrics = new MetricSampler(TheLatestTickAlone);
        var host = TheHost(time, log, metrics, jobs, bundle.CheckInterval);
        var played = TheRunOf(
            () => TheBundledRun(bundle, catalog, host), line, output, error, catalog, out var refused);
        if (played is null)
        {
            return refused;
        }

        // The host's clock, not the world's: a simulation assembly reads no clock, so what the playback took
        // is the host's measurement of it (.claude/rules/determinism.md).
        var started = time.GetTimestamp();
        BundledFailure? met;
        try
        {
            met = TheFailureMet(played, bundle, log);
        }
        catch (ByteFormatException damaged)
        {
            error.WriteLine($"Cannot play '{line.ReplayFile}' back: {damaged.Message}");
            return ExitCode.UsageError;
        }

        var milliseconds = (long)time.GetElapsedTime(started, time.GetTimestamp()).TotalMilliseconds;
        return Answer(bundle, played, met, line, output, milliseconds);
    }

    // The run again, out of the bundle's own copy of its replay. A bundle recorded on engine behaviour this
    // build does not have is refused here rather than where it was read: reading one is allowed so a bug
    // report from another build can still be looked at, and playing it back is not.
    private static ReplayedRun TheBundledRun(
        FailureBundle bundle, ModuleCatalog catalog, ReplayWorldHost host)
    {
        bundle.RefuseUnlessRecordedHere();

        // A bundle holds its replay as bytes and a replay is read from a stream, so the bytes are handed one.
        using var bytes = new MemoryStream(bundle.Replay.ToArray(), writable: false);
        return ReplayedRun.Of(Replay.ReadFrom(bytes, new ReplayReadLimits()), catalog.New, host);
    }

    // The failure the run met again, or null where every tick the playback played held. The same load
    // boundary a scenario run has around a tick: whatever a system of the engine or of a mod threw is named
    // with its tick, its system and that system's module, never with a stack trace a shell has to read.
    private static BundledFailure? TheFailureMet(
        ReplayedRun played, FailureBundle bundle, JsonLinesLog log)
    {
        try
        {
            played.PlayTicks(TheTicksToPlay(bundle));
            return null;
        }
        catch (InvariantFailedException broken)
        {
            return TheBrokenRuleOf(broken, bundle.Failure);
        }
        catch (Exception failure) when (failure is not ByteFormatException)
        {
            return TheEngineErrorOf(played.World, log.System, failure);
        }
    }

    // How many ticks have to run again for the failure to come back: every tick up to and including the one
    // it is at. A claim can name a tick the run never reached, so the ticks the run played bound it; a broken
    // rule and an engine error are always at a tick the run ran.
    private static long TheTicksToPlay(FailureBundle bundle) =>
        IsAClaim(bundle.Failure)
            ? long.Min(bundle.Failure.Tick + 1, bundle.TicksRun)
            : bundle.Failure.Tick + 1;

    // Whether the playback met the failure the bundle records. A broken rule and an engine error are met
    // again as themselves, field for field. A claim is a judgement of the world at its tick and the bundle
    // carries no scenario to judge it by, so what stands for meeting it again is the playback reaching that
    // tick with the state the run recorded and nothing else failing on the way: the claim is a function of
    // that state alone, so a world that matches the run's at every checkpoint fails the claim as the run did.
    private static bool TheFailureCameBack(FailureBundle bundle, ReplayedRun played, BundledFailure? met) =>
        IsAClaim(bundle.Failure)
            ? met is null && played.FirstDifference is null
            : met == bundle.Failure;

    private static bool IsAClaim(BundledFailure failure) =>
        string.Equals(failure.Kind, BundledFailure.FailedClaim, StringComparison.Ordinal);

    // The broken rule the playback met: the one the bundle records where that rule broke again, and the
    // first of the tick otherwise. One tick can break several rules at once, and a reader wants the rule it
    // came for rather than whichever the world checked first.
    private static BundledFailure TheBrokenRuleOf(InvariantFailedException broken, BundledFailure bundled)
    {
        foreach (var failure in broken.Failures)
        {
            if (TheBrokenRule(failure) == bundled)
            {
                return bundled;
            }
        }

        return TheBrokenRule(broken.Failures[0]);
    }

    private static BundledFailure TheBrokenRule(InvariantFailure failure) =>
        new(
            BundledFailure.BrokenRule,
            failure.Tick,
            failure.Invariant.ToString(),
            failure.Source.ToString(),
            failure.Module.ToString(),
            failure.Message);

    // An engine error named as a run names it (ScenarioRun.Failures): a rule whose own code threw is the
    // rule's, and anything else is the system the world was running and that system's module.
    private static BundledFailure TheEngineErrorOf(World world, string system, Exception failure) =>
        failure is InvariantThrewException threw
            ? new BundledFailure(
                BundledFailure.EngineError,
                world.Tick,
                Rule: "",
                threw.Invariant.ToString(),
                threw.Module.ToString(),
                failure.Message)
            : new BundledFailure(
                BundledFailure.EngineError,
                world.Tick,
                Rule: "",
                system,
                ModuleOf(world, system),
                failure.Message);

    private static int Answer(
        FailureBundle bundle,
        ReplayedRun played,
        BundledFailure? met,
        ReplayOptions line,
        TextWriter output,
        long milliseconds)
    {
        var differed = TheFailureCameBack(bundle, played, met)
            ? null
            : WhatDiffered(bundle, played, met);
        var reported = met ?? bundle.Failure;
        if (line.AnswersInJson)
        {
            JsonAnswer.Write(
                output,
                JsonSerializer.Serialize(
                    ReproducedFailure.Of(bundle, played, reported, differed, milliseconds),
                    EconJsonContext.Default.ReproducedFailure));
        }
        else
        {
            Say(bundle, played, reported, differed, output);
        }

        // The failure came back, so the verb leaves the shell what the run left: an engine error is the
        // engine's, and a broken rule and a failed claim are the run's. A failure that did not come back is
        // the bundle failing to reproduce, which is a failed check of this verb's own.
        return differed is null
            && string.Equals(reported.Kind, BundledFailure.EngineError, StringComparison.Ordinal)
                ? ExitCode.EngineError
                : ExitCode.ScenarioFailed;
    }

    // What a reader has to know where the failure did not come back: the world parting from the recording
    // first, because that is why nothing after it matches, then another failure, then none at all.
    private static string WhatDiffered(FailureBundle bundle, ReplayedRun played, BundledFailure? met)
    {
        if (played.FirstDifference is { } first)
        {
            var at = FormattableString.Invariant($"the world came out differently at tick {first.Tick}");
            return $"{at}: the run recorded {TrailRow.Hex(first.Recorded)}, "
                + $"and the playback {TrailRow.Hex(first.Played)}";
        }

        var records = $"the bundle records {Saying(bundle.Failure)}";
        return met is null
            ? FormattableString.Invariant(
                $"{records}, and the playback played {played.World.Tick} ticks with nothing failing")
            : $"{records}, and the playback met {Saying(met)}";
    }

    // A failure in one phrase: what kind it was, what said it - the rule of a broken rule or a failed claim,
    // the system of an engine error - and the tick it is at.
    private static string Saying(BundledFailure failure)
    {
        var what = failure.Rule.Length > 0 ? failure.Rule : failure.Source;
        return FormattableString.Invariant($"{failure.Kind} '{what}' at tick {failure.Tick}");
    }

    // The same facts the JSON answer holds, for a person to read. A failure that came back is the answer the
    // verb was asked for, not an error, so it goes to the output.
    private static void Say(
        FailureBundle bundle, ReplayedRun played, BundledFailure reported, string? differed, TextWriter output)
    {
        var over = FormattableString.Invariant(
            $"{played.World.Tick} ticks, {played.CheckpointsCompared} of {bundle.HashTrail.Count} checkpoints");
        if (differed is null)
        {
            output.WriteLine($"Met the bundled failure again over {over}: {Saying(reported)}.");
            output.WriteLine($"It says: {reported.Message}");
        }
        else
        {
            output.WriteLine($"The bundled failure did not come back over {over}.");
            output.WriteLine($"What differed: {differed}.");
        }
    }
}
