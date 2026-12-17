// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core.Jobs;
using Economicon.Session;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>The peer path of econ run: compare every peer at each checkpoint.</summary>
internal static partial class RunCommand
{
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
        catch (ScenarioContentException refusedOverItsPacks)
        {
            // Before InvalidOperationException, which this is one of: a group is refused over its content
            // with the faults and the code a single world's run is refused with, not as a usage error.
            return TheContentFaultsOf(refusedOverItsPacks, scenario, line, output, error);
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

        return peers.BrokenRules.Count > 0 || peers.Mismatches.Count > 0 || !EveryPeersClaimsHeld(peers)
            ? ExitCode.ScenarioFailed
            : ExitCode.Ok;
    }

    // What a peered run's pass is: every peer played to the end, their state agreed at every checkpoint
    // compared, and every claim of the scenario held in every peer's world.
    private static bool ThePeersAgreedAndTheirClaimsHeld(ScenarioPeers peers) =>
        peers.Errors.Count == 0 && peers.BrokenRules.Count == 0
        && peers.Mismatches.Count == 0 && EveryPeersClaimsHeld(peers);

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

        foreach (var broken in peers.BrokenRules.Take(scenario.Settings.PageSize))
        {
            var failure = broken.Failure;
            output.WriteLine(FormattableString.Invariant(
                $"Rule '{failure.Invariant}' on peer {broken.Peer} in '{failure.Source}' of module '{failure.Module}' broke on tick {failure.Tick}: {failure.Message}"));
        }

        foreach (var met in peers.Errors)
        {
            var where = FormattableString.Invariant(
                $"tick {met.Error.Tick} in system '{met.Error.System}' of module '{met.Error.Module}'");
            output.WriteLine(FormattableString.Invariant(
                $"Engine error on peer {met.Peer} at {where}: {met.Error.Message}"));
        }
    }

}
