// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// What a group of peers sees of its own agreement: at every checkpoint it compares every peer's store
/// hashes against the peer that gathers the turns, counts the checkpoints it compared, and names the tick,
/// the peer and the store of the first one that differs (design section 8).
/// </summary>
// The allocation test counts the bytes of single threads, so nothing else may run beside this fixture.
[NonParallelizable]
public class PeerHashCheckTests
{
    private const int Peers = 4;
    private const int DriftingPeer = 2;
    private const int DriftsAt = 2;
    private const int TicksRun = 5;

    [Test]
    public void TryAdvance_EveryPeerAgreeing_ReportsNoMismatchAndCountsEveryCheckpoint()
    {
        using var peers = new DriftingPeers(Peers);

        Run(peers, TicksRun);

        Assert.Multiple(() =>
        {
            Assert.That(peers.Group.Mismatches, Is.Empty);
            Assert.That(peers.Group.CheckpointsCompared, Is.EqualTo(TicksRun));
        });
    }

    [Test]
    public void TryAdvance_BetweenTwoCheckpoints_ComparesTheCheckpointTicksAlone()
    {
        using var peers = new DriftingPeers(Peers, checkpointInterval: 3);

        Run(peers, ticks: 7);

        Assert.Multiple(() =>
        {
            Assert.That(peers.Group.Mismatches, Is.Empty);

            // Ticks 0, 3 and 6 of the seven are checkpoints; the other four record no hash to compare.
            Assert.That(peers.Group.CheckpointsCompared, Is.EqualTo(3));
        });
    }

    [TestCase("play:stock", TestName = "TryAdvance_OnePeersTableStoreDrifting_NamesTheTickThePeerAndTheStore")]
    [TestCase("play:tons", TestName = "TryAdvance_OnePeersComponentDrifting_NamesTheTickThePeerAndTheStore")]
    public void TryAdvance_OnePeersStoreDrifting_NamesTheTickThePeerAndTheStore(string store)
    {
        using var peers = new DriftingPeers(Peers, drifting: DriftingPeer, store: store, at: DriftsAt);

        Run(peers, TicksRun);

        var mismatch = peers.Group.Mismatches[0];
        Assert.Multiple(() =>
        {
            Assert.That(mismatch.Tick, Is.EqualTo(DriftsAt));
            Assert.That(mismatch.Peer, Is.EqualTo(DriftingPeer));
            Assert.That(mismatch.Store.ToString(), Is.EqualTo(store));
            Assert.That(mismatch.Found, Is.Not.EqualTo(mismatch.Expected));
        });
    }

    [Test]
    public void TryAdvance_FourPeersAndOneDrifting_NamesNoPeerThatAgrees()
    {
        using var peers = new DriftingPeers(Peers, drifting: DriftingPeer, store: "play:stock", at: DriftsAt);

        Run(peers, TicksRun);

        var named = new List<int>();
        foreach (var mismatch in peers.Group.Mismatches)
        {
            named.Add(mismatch.Peer);
        }

        Assert.Multiple(() =>
        {
            Assert.That(named, Is.EqualTo(new[] { DriftingPeer }));

            // The three that agree hold one state, which is what makes naming any of them wrong.
            Assert.That(peers.Worlds[1].FinalStateHash(), Is.EqualTo(peers.Worlds[0].FinalStateHash()));
            Assert.That(peers.Worlds[3].FinalStateHash(), Is.EqualTo(peers.Worlds[0].FinalStateHash()));
        });
    }

    [Test]
    public void Build_WorldsOfDifferentStores_RefusesTheGroup()
    {
        // A world of its own per peer, each from its own host: one host builds one world (WorldHost).
        using var drifting = new WorldHost();
        using var ordering = new WorldHost();
        var setup = new PeerGroupBuilder([drifting.Build(new DriftModule()), ordering.Build(new OrdersModule())])
        {
            SlotCount = 2,
            TurnDelay = 2,
            CommandTypes = [],
            Fingerprints = [Plays.FingerprintOf(new DriftModule()), Plays.FingerprintOf(new OrdersModule())],
        };

        var refused = Assert.Throws<ArgumentException>(() => setup.Build());
        Assert.That(refused!.Message, Does.Contain("peer 1").And.Contains("play:stock"));
    }

    [Test]
    public void TryAdvance_AtACheckpointAfterWarmUp_AllocatesNothingOnTheTickThreadOrAnyWorker()
    {
        const int warmUpTicks = 100;
        const int measuredTicks = 1_000;

        using var peers = new DriftingPeers(peerCount: 2);
        var ticksRun = 0;

        var allocated = Allocation.MeasureEveryThread(
            warmUpTicks,
            measuredTicks,
            _ => ticksRun += peers.Group.TryAdvance() ? 1 : 0,
            peers.BytesOnTheWorkers);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero);
            Assert.That(allocated.OnOtherThreads, Is.Zero);

            // Every tick was a checkpoint, so every tick compared the peers: the path the bytes are counted of.
            Assert.That(ticksRun, Is.EqualTo(warmUpTicks + measuredTicks));
            Assert.That(peers.Group.CheckpointsCompared, Is.EqualTo(warmUpTicks + measuredTicks));
            Assert.That(peers.Group.Mismatches, Is.Empty);
        });
    }

    [Test]
    public void Build_WorldsOfDifferentCheckpointIntervals_RefusesTheGroup()
    {
        // A world of its own per peer, each from its own host: one host builds one world (WorldHost).
        using var ordering = new WorldHost { CheckpointInterval = 1 };
        using var slower = new WorldHost { CheckpointInterval = 5 };
        var setup = new PeerGroupBuilder([ordering.Build(new DriftModule()), slower.Build(new DriftModule())])
        {
            SlotCount = 2,
            TurnDelay = 2,
            CommandTypes = [],
            Fingerprints = [Plays.FingerprintOf(new DriftModule()), Plays.FingerprintOf(new DriftModule())],
        };

        // Refused at the start, because six ticks of these two worlds reported "mismatch tick 1 peer 1 store
        // play:stock" where both had recorded tick 0 and tick 5 alone, and agreed at both
        // (work/m2-multi-peer-checks/progress.md, T9).
        var refused = Assert.Throws<ArgumentException>(() => setup.Build());
        Assert.That(refused!.Message, Does.Contain("peer 1").And.Contains("every 5 ticks").And.Contains("every 1,"));
    }

    private static void Run(DriftingPeers peers, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            Assert.That(peers.Group.TryAdvance(), Is.True);
        }
    }

    // One world per peer, every peer running the same module but the one a test drifts: the only way to make
    // a peer's state differ, since a world refuses a write to a store from outside a system.
    private sealed class DriftingPeers : IDisposable
    {
        private const int NoPeer = -1;

        private readonly WorldHost[] _hosts;
        private readonly WorkerBytes[] _workers;

        internal DriftingPeers(
            int peerCount,
            int checkpointInterval = 1,
            int drifting = NoPeer,
            string store = "none:none",
            long at = DriftModule.Never)
        {
            _hosts = new WorldHost[peerCount];
            _workers = new WorkerBytes[peerCount];
            Worlds = new World[peerCount];
            var modules = new IReadOnlyList<IModule>[peerCount];
            for (var peer = 0; peer < peerCount; peer++)
            {
                _hosts[peer] = new WorldHost { CheckpointInterval = checkpointInterval };

                // The worlds of a host run their systems on one thread (WorldHost), and each host has a
                // pool of its own, so an allocation test reads every peer's workers.
                _workers[peer] = new WorkerBytes(_hosts[peer].Jobs, threadCount: 1);
                var drifts = peer == drifting ? at : DriftModule.Never;
                var drifted = new NamespacedId(store);
                modules[peer] = [new DriftModule(
                    stockDriftsAt: drifted == DriftModule.StockId ? drifts : DriftModule.Never,
                    tonsDriftsAt: drifted == DriftModule.TonsId ? drifts : DriftModule.Never)];
                Worlds[peer] = _hosts[peer].Build(modules[peer]);
            }

            Group = new PeerGroupBuilder(Worlds)
            {
                SlotCount = peerCount,
                TurnDelay = 2,
                CommandTypes = [],
                Fingerprints = Plays.FingerprintsOf(modules),
            }.Build();
        }

        internal World[] Worlds { get; }

        internal PeerGroup Group { get; }

        /// <summary>What the worker threads of every peer's pool have allocated, summed.</summary>
        internal long BytesOnTheWorkers()
        {
            var bytes = 0L;
            foreach (var workers in _workers)
            {
                bytes += workers.Read();
            }

            return bytes;
        }

        public void Dispose()
        {
            foreach (var host in _hosts)
            {
                host.Dispose();
            }
        }
    }
}
