// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The scenarios the engine ships, run as several peers of one game in one process: every peer builds its own
/// world from the same file and seed, submits the orders of the slots it owns two ticks ahead, and takes every
/// tick from the turn peer 0 ordered. What the goal asks these runs to show is that the peers do not drift -
/// each applies the same commands, the ones its world refused included, in the same order, and each answers
/// the scenario's own claims the same way (work/m2-multi-peer-checks/goal.md, Done when 1).
/// </summary>
/// <remarks>
/// Multi-peer runs are slow-tier: four worlds of a load scenario is four times the ticks, and what CI proves
/// here is that the peers agree, not how fast they are (goal.md, Multi-peer runs in tests go in the slow tier).
/// </remarks>
public class ScenarioPeersTests
{
    // k, as the goal's runs use it: a command submitted while a tick runs reaches the tick after next.
    private const int TurnDelay = 2;

    [Category("Slow")]
    [TestCase("core-load", 2, 0)]
    [TestCase("core-load", 4, 0)]
    [TestCase("autosave-load", 2, 0)]
    [TestCase("autosave-load", 4, 0)]
    [TestCase("turn-order", 2, 10)]
    [TestCase("turn-order", 4, 10)]
    public void Run_AtTurnDelayTwo_AppliesTheSameCommandsOnEveryPeerInTheSameOrder(
        string scenario, int peerCount, int commands)
    {
        using var jobs = new JobScheduler(threadCount: 1);
        using var peers = RunOf(scenario, peerCount, jobs);

        var applied = TheCommandsOfEveryPeer(peers);

        Assert.Multiple(() =>
        {
            Assert.That(applied[0].Length, Is.EqualTo(commands), "the commands peer 0 applied");
            Assert.That(ThePeersThatAgreeWith(applied), Is.EqualTo(peerCount), "the peers of one command log");
        });
    }

    [Category("Slow")]
    [TestCase("core-load", 2, 0)]
    [TestCase("core-load", 4, 0)]
    [TestCase("autosave-load", 2, 4)]
    [TestCase("autosave-load", 4, 4)]
    [TestCase("turn-order", 2, 6)]
    [TestCase("turn-order", 4, 6)]
    public void Run_AtTurnDelayTwo_HoldsTheScenariosClaimsOnEveryPeer(string scenario, int peerCount, int claims)
    {
        using var jobs = new JobScheduler(threadCount: 1);
        using var peers = RunOf(scenario, peerCount, jobs);

        Assert.Multiple(() =>
        {
            Assert.That(peers.ClaimsOf(0).Count, Is.EqualTo(claims), "the claims the scenario makes");
            Assert.That(ThePeersThatPassed(peers), Is.EqualTo(peerCount), "the peers whose claims all held");
        });
    }

    [Category("Slow")]
    [TestCase("turn-order", 2)]
    [TestCase("turn-order", 4)]
    public void Run_AtTurnDelayTwo_ComparesEveryCheckpointAndFindsNoMismatch(string scenario, int peerCount)
    {
        using var jobs = new JobScheduler(threadCount: 1);
        var file = ScenarioFile.ReadFrom(PathOf(scenario));

        using var peers = RunOf(scenario, peerCount, jobs);

        Assert.Multiple(() =>
        {
            Assert.That(peers.Mismatches, Is.Empty, "the peers whose state differed from peer 0's");

            // This scenario hashes every tick, so each of its ticks is a checkpoint the run compared.
            Assert.That(peers.CheckpointsCompared, Is.EqualTo(file.Ticks), "the checkpoints compared");
            Assert.That(file.Settings.CheckpointInterval, Is.EqualTo(1), "a checkpoint at every tick");
        });
    }

    [TestCase(0)]
    [TestCase(3)]
    public void Start_ATurnDelayNoScriptedOrderCouldReach_RefusesTheRun(int turnDelay)
    {
        using var jobs = new JobScheduler(threadCount: 1);
        var file = ScenarioFile.ReadFrom(PathOf("turn-order"));

        var refused = Assert.Throws<ArgumentOutOfRangeException>(() => ScenarioPeers.Start(
            file, ModuleCatalog.OfTheEngine, TimeProvider.System, jobs, peerCount: 2, turnDelay,
            recordsCommands: false));

        Assert.That(refused.Message, Does.Contain("turn delay of 1 to 2"));
    }

    [TestCase(1)]
    [TestCase(9)]
    public void Start_APeerCountOutsideWhatOneRunPlays_RefusesTheRun(int peerCount)
    {
        using var jobs = new JobScheduler(threadCount: 1);
        var file = ScenarioFile.ReadFrom(PathOf("turn-order"));

        Assert.Throws<ArgumentOutOfRangeException>(() => ScenarioPeers.Start(
            file, ModuleCatalog.OfTheEngine, TimeProvider.System, jobs, peerCount, TurnDelay,
            recordsCommands: false));
    }

    /// <summary>The shipped file, as it is published beside the binary.</summary>
    private static string PathOf(string scenario) =>
        Path.Combine(AppContext.BaseDirectory, "scenarios", scenario + ".json");

    private static ScenarioPeers RunOf(string scenario, int peerCount, JobScheduler jobs)
    {
        var file = ScenarioFile.ReadFrom(PathOf(scenario));
        var peers = ScenarioPeers.Start(
            file, ModuleCatalog.OfTheEngine, TimeProvider.System, jobs, peerCount, TurnDelay,
            recordsCommands: true);
        try
        {
            while (peers.TicksRun < file.Ticks && peers.AdvanceTick())
            {
            }

            Assert.That(peers.TicksRun, Is.EqualTo(file.Ticks), "the ticks every peer ran");
            return peers;
        }
        catch
        {
            peers.Dispose();
            throw;
        }
    }

    private static string[][] TheCommandsOfEveryPeer(ScenarioPeers peers)
    {
        var logs = new string[peers.PeerCount][];
        for (var peer = 0; peer < logs.Length; peer++)
        {
            logs[peer] = CommandsLoggedIn(peers.CommandLogOf(peer));
        }

        return logs;
    }

    private static string[] CommandsLoggedIn(byte[] log)
    {
        var read = new List<string>();
        var reader = new CommandLogReader(log);
        while (reader.TryReadNext(out var command))
        {
            read.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"tick {command.TargetTick} slot {command.PlayerSlot} sequence {command.Sequence} "
                + $"{command.Type} payload {Convert.ToHexString(command.Payload)}"));
        }

        return [.. read];
    }

    // How many peers logged what peer 0 logged, record for record: the peer count itself where none drifted.
    private static int ThePeersThatAgreeWith(string[][] logs)
    {
        var agreed = 0;
        foreach (var log in logs)
        {
            if (log.SequenceEqual(logs[0], StringComparer.Ordinal))
            {
                agreed++;
            }
        }

        return agreed;
    }

    private static int ThePeersThatPassed(ScenarioPeers peers)
    {
        var passed = 0;
        for (var peer = 0; peer < peers.PeerCount; peer++)
        {
            if (peers.ClaimsOf(peer).Held)
            {
                passed++;
            }
        }

        return passed;
    }
}
