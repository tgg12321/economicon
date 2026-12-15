// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core.Jobs;
using Economicon.Session;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ run &lt;scenario&gt;</c>: reads the scenario file, builds its world from the modules the
/// catalog has for the ones it names, runs its ticks, and leaves a run folder holding the report, the log
/// and the trace it was asked for. With <c>--peers N</c> it plays the same file as N peers of one game
/// instead and compares their state at every checkpoint (<see cref="ScenarioPeers"/>).
/// <see cref="Program"/> dispatches to it.
/// </summary>
internal static class RunCommand
{
    internal static int Run(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, ModuleCatalog catalog)
    {
        if (!TheCommandLine(options, out var line))
        {
            error.WriteLine($"Usage: {Verbs.Run.Usage}. Got: econ run {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        if (line.Peers is { } asked && !APeerCountOneRunPlays(asked, error))
        {
            return ExitCode.UsageError;
        }

        if (line.Peers is not null && line.Shared.WritesTrace)
        {
            error.WriteLine("Cannot run as peers with --trace: a peered run writes no run folder to hold a trace.");
            return ExitCode.UsageError;
        }

        ScenarioFile scenario;
        IModule[] modules;
        try
        {
            scenario = ScenarioFile.ReadFrom(line.Shared.Scenario);
            modules = catalog.Build(scenario);
        }
        catch (InvalidOperationException refused)
        {
            error.WriteLine(refused.Message);
            return ExitCode.UsageError;
        }

        // A peered run leaves these modules unused and builds its own per peer, but the catalog is still
        // asked for them here: a scenario naming a module no catalog has is refused before anything runs,
        // however many peers were asked for.
        return line.Peers is { } peerCount
            ? RunTheScenarioAsPeers(scenario, catalog, peerCount, line.Shared, output, error, time)
            : RunTheScenario(scenario, modules, line.Shared, output, error, time);
    }

    // Both of these are wrong with the command line rather than with the scenario, so neither is worth
    // reading the file for: a count no run plays, and a trace a peered run has no run folder to write.
    private static bool APeerCountOneRunPlays(int peers, TextWriter error)
    {
        if (peers < PeerGroup.FewestPeers || peers > ScenarioPeers.MostPeers)
        {
            error.WriteLine(FormattableString.Invariant(
                $"Cannot run as {peers} peers: econ run --peers plays a scenario as {PeerGroup.FewestPeers} to {ScenarioPeers.MostPeers} peers."));
            return false;
        }

        return true;
    }

    private static int RunTheScenarioAsPeers(
        ScenarioFile scenario, ModuleCatalog catalog, int peerCount, RunOptions line, TextWriter output,
        TextWriter error, TimeProvider time)
    {
        using var jobs = new JobScheduler(line.JobThreads ?? scenario.Settings.WorkerThreads ?? JobThreads.Default);
        ScenarioPeers peers;

        // The same three answers the solo run gives for a scenario that cannot start, and one more: peers
        // that would not simulate the same game are refused before the first tick, which is the engine
        // saying no rather than the file being wrong, so it earns the engine's own code.
        try
        {
            peers = ScenarioPeers.Start(
                scenario, catalog, time, jobs, peerCount, ScenarioPeers.LongestTurnDelay, recordsCommands: false);
        }
        catch (SessionStartRefusedException refused)
        {
            // Before InvalidOperationException, which this is one of: a refused start names the peer.
            return TheRefusalOf(refused, line, output, error);
        }
        catch (WorldLoadException cannotLoad)
        {
            error.WriteLine($"Cannot run '{scenario.Path}': {cannotLoad.Message}");
            return ExitCode.UsageError;
        }
        catch (InvalidOperationException claimsWhatIsNotThere)
        {
            error.WriteLine(claimsWhatIsNotThere.Message);
            return ExitCode.UsageError;
        }

        using (peers)
        {
            // Stopping at the first disagreement is the point of comparing: the group compares no checkpoint
            // after one, so ticking on would only carry worlds that have already parted further apart.
            for (var tick = 0; tick < scenario.Ticks && peers.Mismatches.Count == 0 && peers.AdvanceTick(); tick++)
            {
                // Every tick's own work is the group's: it compares the peers' state at each checkpoint.
            }

            TheAnswerOfThePeers(peers, scenario, line, output);
            return TheCodeEarnedBy(peers);
        }
    }

    // A start the engine refused, which is no run at all: the line a person reads on the error stream, and
    // the refusal's own fields for a tool, as a refused playback gives them (ReplayCommand).
    private static int TheRefusalOf(
        SessionStartRefusedException refused, RunOptions line, TextWriter output, TextWriter error)
    {
        error.WriteLine(refused.Message);
        if (line.AnswersInJson)
        {
            JsonAnswer.Write(
                output,
                JsonSerializer.Serialize(PeersRefused.Of(refused), EconJsonContext.Default.PeersRefused));
        }

        return ExitCode.EngineError;
    }

    private static void TheAnswerOfThePeers(
        ScenarioPeers peers, ScenarioFile scenario, RunOptions line, TextWriter output)
    {
        var held = ThePeersAgreedAndTheirClaimsHeld(peers);
        if (line.AnswersInJson)
        {
            JsonAnswer.Write(
                output,
                JsonSerializer.Serialize(
                    PeeredRunSummary.Of(peers, scenario, held), EconJsonContext.Default.PeeredRunSummary));
        }
        else
        {
            SayOfThePeers(peers, scenario, held, output);
        }
    }

    // The heavier answer first, as one run and a sweep of them both give it (design section 9): a system
    // that threw is the engine's own error, while a state the peers do not share is this run's failure, as
    // a claim that did not hold is.
    private static int TheCodeEarnedBy(ScenarioPeers peers)
    {
        if (peers.Errors.Count > 0)
        {
            return ExitCode.EngineError;
        }

        return peers.Mismatches.Count > 0 || !EveryPeersClaimsHeld(peers)
            ? ExitCode.ScenarioFailed
            : ExitCode.Ok;
    }

    // What a peered run's pass is: every peer played to the end, their state agreed at every checkpoint
    // compared, and every claim of the scenario held in every peer's world.
    private static bool ThePeersAgreedAndTheirClaimsHeld(ScenarioPeers peers) =>
        peers.Errors.Count == 0 && peers.Mismatches.Count == 0 && EveryPeersClaimsHeld(peers);

    private static bool EveryPeersClaimsHeld(ScenarioPeers peers)
    {
        for (var peer = 0; peer < peers.PeerCount; peer++)
        {
            if (!peers.ClaimsOf(peer).Held)
            {
                return false;
            }
        }

        return true;
    }

    // The same facts the JSON summary holds, for a person to read, and bounded the same way.
    private static void SayOfThePeers(
        ScenarioPeers peers, ScenarioFile scenario, bool held, TextWriter output)
    {
        var ticks = FormattableString.Invariant(
            $"{peers.TicksRun} of {scenario.Ticks} ticks of {peers.SystemCount} systems, seed {scenario.Seed.Value}");
        output.WriteLine(FormattableString.Invariant(
            $"Ran '{scenario.Name}' as {peers.PeerCount} peers at turn delay {peers.TurnDelay}: {ticks}. {(held ? "Pass" : "Fail")}."));
        output.WriteLine(FormattableString.Invariant(
            $"Compared {peers.CheckpointsCompared} checkpoints of every peer's state: {(peers.Mismatches.Count == 0 ? "they agree" : "they do not agree")}."));
        foreach (var mismatch in peers.Mismatches)
        {
            // Bounded by the group itself: it holds one mismatch per peer and compares nothing after the
            // first, so this list is never longer than the peers asked for.
            output.WriteLine(FormattableString.Invariant(
                $"State differs at tick {mismatch.Tick} in store '{mismatch.Store}': peer {mismatch.Peer} holds {StoreHashReport.Text(mismatch.Found)} where peer {PeerGroup.OrderingPeer} holds {StoreHashReport.Text(mismatch.Expected)}."));
        }

        for (var peer = 0; peer < peers.PeerCount; peer++)
        {
            SayWhatDidNotHold(peers.ClaimsOf(peer).All, peer, scenario.Settings.PageSize, output);
        }

        foreach (var met in peers.Errors)
        {
            var where = FormattableString.Invariant(
                $"tick {met.Error.Tick} in system '{met.Error.System}' of module '{met.Error.Module}'");
            output.WriteLine(FormattableString.Invariant(
                $"Engine error on peer {met.Peer} at {where}: {met.Error.Message}"));
        }
    }

    private static int RunTheScenario(
        ScenarioFile scenario, IModule[] modules, RunOptions line, TextWriter output, TextWriter error,
        TimeProvider time)
    {
        using var jobs = new JobScheduler(line.JobThreads ?? scenario.Settings.WorkerThreads ?? JobThreads.Default);
        var folder = RunFolder.New(line.RunsFolder, time);
        ScenarioRun run;

        // A world that cannot be built from the modules the scenario named is a scenario that cannot run: the
        // modules are its own, so what is wrong with them is wrong with the file.
        try
        {
            run = ScenarioRun.Start(
                scenario, modules, folder, time, jobs, line.WritesTrace, line.CapturesHitches);
        }
        catch (WorldLoadException cannotLoad)
        {
            error.WriteLine($"Cannot run '{scenario.Path}': {cannotLoad.Message}");
            return ExitCode.UsageError;
        }
        catch (InvalidOperationException claimsWhatIsNotThere)
        {
            // A claim about state the world has not is wrong with the scenario file, as a module it does not
            // have is: the message already names the file, the selector and the part that is wrong.
            error.WriteLine(claimsWhatIsNotThere.Message);
            return ExitCode.UsageError;
        }

        using (run)
        {
            for (var tick = 0; tick < scenario.Ticks && run.AdvanceTick(); tick++)
            {
                // Every tick's own work is the run's: it records what the tick cost and writes the hash of a
                // checkpoint into the report as it goes.
            }

            var exitCode = run.Finish();
            if (line.AnswersInJson)
            {
                JsonAnswer.Write(
                    output,
                    JsonSerializer.Serialize(RunSummary.Of(run, scenario), EconJsonContext.Default.RunSummary));
            }
            else
            {
                Say(run, scenario, output);
            }

            return exitCode;
        }
    }

    // The same facts the JSON summary holds, for a person to read, and bounded the same way.
    private static void Say(ScenarioRun run, ScenarioFile scenario, TextWriter output)
    {
        var ticks = FormattableString.Invariant(
            $"{run.TicksRun} of {scenario.Ticks} ticks of {run.SystemCount} systems, seed {scenario.Seed.Value}");
        output.WriteLine($"Ran '{scenario.Name}': {ticks}. {(run.Passed ? "Pass" : "Fail")}.");
        output.WriteLine($"Run {run.Folder.RunId} written to {run.Folder.Path}");
        SayWhatDidNotHold(run.Claims, peer: null, scenario.Settings.PageSize, output);
        foreach (var error in run.Errors)
        {
            var where = FormattableString.Invariant(
                $"tick {error.Tick} in system '{error.System}' of module '{error.Module}'");
            output.WriteLine($"Engine error at {where}: {error.Message}");
        }
    }

    // Bounded (.claude/rules/visibility.md): a page of the claims that did not hold and then how many there
    // were in all, so a scenario of a thousand claims does not fill a shell with them. Every claim is in
    // report.json whatever is printed.
    private static void SayWhatDidNotHold(
        ReadOnlySpan<JudgedAssertion> claims, int? peer, int pageSize, TextWriter output)
    {
        // The same claims judged once per peer, so each line says whose they are; one world's run has no
        // peer to name and reads as it always has.
        var whose = peer is { } which ? FormattableString.Invariant($"of peer {which} ") : string.Empty;
        var failed = 0;
        foreach (var claim in claims)
        {
            if (claim.Held)
            {
                continue;
            }

            failed++;
            if (failed <= pageSize)
            {
                output.WriteLine($"Claim {whose}'{claim.Selector}' {Said(claim)}");
            }
        }

        if (failed > 0)
        {
            output.WriteLine(FormattableString.Invariant(
                $"{failed} of {claims.Length} claims {whose}did not hold, {int.Min(failed, pageSize)} of them listed."));
        }
    }

    private static string Said(JudgedAssertion claim)
    {
        if (claim.Judged)
        {
            return FormattableString.Invariant(
                $"at tick {claim.Tick}: expected {AssertedValue.Written(claim.Kind, claim.Expected)}, was {AssertedValue.Written(claim.Kind, claim.Actual)}");
        }

        return claim.Reached
            ? FormattableString.Invariant(
                $"at tick {claim.Tick}: expected {AssertedValue.Written(claim.Kind, claim.Expected)}, and that state was not in the world")
            : FormattableString.Invariant($"was never judged: the run did not reach tick {claim.Tick}");
    }

    // --peers is this verb's own option, taken here rather than in RunOptions, which econ sweep shares: a
    // sweep runs many worlds of one scenario, which is not the same thing as one world played by many peers.
    private static bool TheCommandLine(string[] options, out RunCommandLine line)
    {
        var shared = new RunOptions();
        var peers = default(int?);
        line = new RunCommandLine(shared, peers);
        var rest = options.AsSpan();
        while (rest.Length > 0)
        {
            switch (rest)
            {
                case ["--peers", var count, ..] when APeerCount(count, out var asked):
                    peers = asked;
                    rest = rest[2..];
                    break;
                default:
                    var took = shared.Take(rest);
                    if (took == 0)
                    {
                        return false;
                    }

                    rest = rest[took..];
                    break;
            }
        }

        line = new RunCommandLine(shared, peers);
        return shared.Scenario.Length > 0;
    }

    private static bool APeerCount(string text, out int count) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count);

    /// <summary>The options of one <c>econ run</c>: the ones it shares with a sweep, and how many peers.</summary>
    /// <param name="Shared">The options econ run and econ sweep both take.</param>
    /// <param name="Peers">How many peers the scenario is played as, or nothing where it is played as one world.</param>
    private readonly record struct RunCommandLine(RunOptions Shared, int? Peers);
}
