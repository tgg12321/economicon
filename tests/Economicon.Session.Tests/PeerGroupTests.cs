// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Persistence;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// Several peers of one game in one process: each its own world over one loopback network, peer 0 gathering
/// every turn, and every peer applying the same commands in the same order (design section 8).
/// </summary>
[TestFixture]
internal sealed class PeerGroupTests
{
    [Test]
    public void Build_FourWorlds_GivesEachPeerItsOwnSessionOverOneNetwork()
    {
        using var peers = FourPeers(slotCount: 4, turnDelay: 2);

        Assert.Multiple(() =>
        {
            Assert.That(peers.Group.PeerCount, Is.EqualTo(4));
            Assert.That(peers.Group.SlotCount, Is.EqualTo(4));
            Assert.That(peers.Group.TurnDelay, Is.EqualTo(2));
            Assert.That(peers.Group.PeerAt(0).LastGatheredTurnTick, Is.EqualTo(-1), "peer 0 gathers");
            Assert.That(peers.Group.PeerAt(3).LastGatheredTurnTick, Is.EqualTo(-1), "peer 3 does not");
        });
        for (var peer = 1; peer < peers.Group.PeerCount; peer++)
        {
            Assert.That(peers.Group.PeerAt(peer), Is.Not.SameAs(peers.Group.PeerAt(0)));
        }
    }

    [TestCase(0, 0)]
    [TestCase(1, 1)]
    [TestCase(2, 2)]
    [TestCase(3, 3)]
    [TestCase(4, 0)]
    [TestCase(5, 1)]
    public void PeerOwning_MoreSlotsThanPeers_GivesSlotToThePeerItsNumberFallsOn(int slot, int peer)
    {
        using var peers = FourPeers(slotCount: 6, turnDelay: 2);

        Assert.That(peers.Group.PeerOwning(slot), Is.EqualTo(peer));
    }

    [Test]
    public void Submit_ACommandOfASlot_SendsItFromThePeerThatOwnsThatSlot()
    {
        using var peers = FourPeers(slotCount: 4, turnDelay: 2);

        peers.Group.Submit(2, Plays.PostType, Plays.PayloadOf(new Order(Row: 2, Amount: 3)));

        Assert.Multiple(() =>
        {
            Assert.That(peers.Group.PeerAt(2).NextSequenceFor(2), Is.EqualTo(1), "peer 2 holds slot 2");
            Assert.That(peers.Group.PeerAt(0).NextSequenceFor(2), Is.EqualTo(0), "peer 0 does not");
        });
    }

    [Test]
    public void TryAdvance_AtTurnDelayTwo_AppliesTheSameCommandsOnEveryPeerInTheSameOrder()
    {
        using var peers = FourPeers(slotCount: 4, turnDelay: 2, recordsCommands: true);

        for (var tick = 0; tick < 5; tick++)
        {
            for (var slot = peers.Group.SlotCount - 1; slot >= 0; slot--)
            {
                peers.Group.Submit(slot, Plays.PostType, Plays.PayloadOf(new Order(slot, slot + 1)));
            }

            Assert.That(peers.Group.TryAdvance(), Is.True);
        }

        var logs = peers.CommandsLogged();
        Assert.That(logs[0], Is.Not.Empty);
        for (var peer = 1; peer < logs.Length; peer++)
        {
            Assert.That(logs[peer], Is.EqualTo(logs[0]), $"peer {peer} applied other commands");
        }
    }

    [Test]
    public void TryAdvance_AtTurnDelayTwo_LeavesEveryPeerTheSameWorld()
    {
        using var peers = FourPeers(slotCount: 4, turnDelay: 2);

        for (var tick = 0; tick < 5; tick++)
        {
            for (var slot = 0; slot < peers.Group.SlotCount; slot++)
            {
                peers.Group.Submit(slot, Plays.PostType, Plays.PayloadOf(new Order(slot, slot + 1)));
            }

            Assert.That(peers.Group.TryAdvance(), Is.True);
        }

        var first = Plays.TrailOf(peers.Worlds[0]);
        Assert.That(first, Is.Not.Empty);
        for (var peer = 1; peer < peers.Worlds.Length; peer++)
        {
            Assert.That(Plays.TrailOf(peers.Worlds[peer]), Is.EqualTo(first), $"peer {peer} ran another world");
        }
    }

    [Test]
    public void TryAdvance_OnAPeerWhoseTurnHasNotArrived_RunsNoTick()
    {
        using var peers = FourPeers(slotCount: 4, turnDelay: 2);

        var ranEarly = peers.Group.PeerAt(1).TryAdvance();
        var waitingOn = peers.Group.PeerAt(1).WaitingOnTurnForTick;
        var tickBefore = peers.Worlds[1].Tick;
        peers.Group.PeerAt(0).TryAdvance();

        Assert.Multiple(() =>
        {
            Assert.That(ranEarly, Is.False, "peer 1 ran before peer 0 sent the turn");
            Assert.That(waitingOn, Is.EqualTo(0));
            Assert.That(tickBefore, Is.EqualTo(0));
            Assert.That(peers.Group.PeerAt(1).TryAdvance(), Is.True, "the turn has arrived now");
            Assert.That(peers.Worlds[1].Tick, Is.EqualTo(1));
        });
    }

    [Test]
    public void Build_OneWorld_RefusesTheGroup()
    {
        using var host = new WorldHost();
        var world = host.Build(new OrdersModule());

        var refusal = Assert.Throws<ArgumentException>(() => Builder([world]).Build());

        Assert.That(refusal!.Message, Does.Contain("1 world"));
    }

    [Test]
    public void Build_CommandLogsThatAreNotOnePerPeer_RefusesTheGroup()
    {
        using var hosts = new PeeredWorlds(2, slotCount: 2, turnDelay: 2, recordsCommands: false);
        using var log = Plays.LogWriter(new MemoryStream());

        var refusal = Assert.Throws<ArgumentException>(
            () => Builder(hosts.Worlds, commandLogs: [log]).Build());

        Assert.That(refusal!.Message, Does.Contain("2 peers"));
    }

    [Test]
    public void Submit_ASlotTheGroupDoesNotHold_Throws()
    {
        using var peers = FourPeers(slotCount: 2, turnDelay: 2);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => peers.Group.Submit(2, Plays.PostType, Plays.PayloadOf(new Order(Row: 0, Amount: 1))));
    }

    [Test]
    public void Build_TheMostPeersEachClaimingTheLargestModuleList_StartsTheGame()
    {
        using var peers = new PeeredWorlds(
            PeerGroup.MostPeers,
            slotCount: 2,
            turnDelay: 2,
            recordsCommands: false,
            claims: TheSameClaimPerPeer(PeerGroup.MostPeers, Plays.LongestNamedModules(SessionStartClaim.MostModules)));

        Assert.That(peers.Group.PeerCount, Is.EqualTo(PeerGroup.MostPeers));
    }

    [Test]
    public void Build_TheMostPeersWhereTheLastClaimsAnotherVersion_RefusesThatPeer()
    {
        var claims = TheSameClaimPerPeer(
            PeerGroup.MostPeers, Plays.LongestNamedModules(SessionStartClaim.MostModules));
        var differing = Plays.LongestNamedModules(SessionStartClaim.MostModules);
        differing[^1] = new TradeRulesModule(new ModuleVersion(99, 0, 0)) { Named = differing[^1].Id };
        claims[^1] = differing;

        var refusal = Assert.Throws<SessionStartRefusedException>(
            () => BuildPeers(PeerGroup.MostPeers, claims));

        Assert.That(refusal!.Peer, Is.EqualTo(PeerGroup.MostPeers - 1));
    }

    [Test]
    public void Constructor_MoreWorldsThanAGroupPlays_Throws()
    {
        var worlds = new World[PeerGroup.MostPeers + 1];

        var refusal = Assert.Throws<ArgumentException>(() => Builder(worlds));

        Assert.That(refusal!.Message, Does.Contain(PeerGroup.MostPeers.ToString(CultureInfo.InvariantCulture)));
    }

    [TestCase(4096, 12)]
    [TestCase(64, 1024)]
    public void TryAdvance_TwoFullBatchesInFlight_AppliesBothOnEveryPeer(int commands, int payloadBytes)
    {
        using var peers = new PeeredWorlds(
            4, slotCount: 2, turnDelay: 2, recordsCommands: true, paddingBytes: payloadBytes - Order.ByteCount);
        var payload = new byte[payloadBytes];
        Plays.PayloadOf(new Order(Row: 0, Amount: 1)).CopyTo(payload, 0);

        for (var batch = 0; batch < 2; batch++)
        {
            for (var command = 0; command < commands; command++)
            {
                peers.Group.Submit(1, Plays.PostType, payload);
            }

            Assert.That(peers.Group.TryAdvance(), Is.True);
        }

        Assert.That(peers.Group.TryAdvance(), Is.True);
        Assert.That(peers.Group.TryAdvance(), Is.True);
        Assert.That(peers.Worlds.Select(world => world.Tick), Is.All.EqualTo(4));
        Assert.That(peers.Worlds.Select(world => world.GetStore(new Economicon.Core.NamespacedId(OrdersModule.Ledger)))
            .Cast<TableStore>().Select(store => store.Read<long>(OrdersModule.PostedInTick)[0]), Is.All.EqualTo(2));
        Assert.That(peers.CommandsLogged().Select(log => log.Length), Is.All.EqualTo(2 * commands));
    }

    [Test]
    public void Constructor_GroupBuildThrows_DisposesEveryWorldHost()
    {
        using var first = new WorldHost();
        using var second = new WorldHost();
        var hosts = new[] { first, second };

        Assert.Throws<ArgumentException>(() => new PeeredWorlds(
            2, 2, 2, recordsCommands: false, claims: [], hosts: hosts));

        Assert.Throws<ObjectDisposedException>(() => first.Jobs.Run(new EmptyJob(), 0, 1));
        Assert.Throws<ObjectDisposedException>(() => second.Jobs.Run(new EmptyJob(), 0, 1));
    }

    private sealed class EmptyJob : Economicon.Core.Jobs.ChunkJob
    {
        public override void RunChunk(in Economicon.Core.Jobs.Chunk chunk) { }
    }

    private static PeerGroupBuilder Builder(
        World[] worlds,
        int slotCount = 2,
        int turnDelay = 2,
        IReadOnlyList<CommandLogWriter>? commandLogs = null,
        IReadOnlyList<IReadOnlyList<IModule>>? claims = null) =>
        new(worlds)
        {
            SlotCount = slotCount,
            TurnDelay = turnDelay,
            CommandTypes = [Plays.PostType],
            Fingerprints = Plays.FingerprintsOf(claims ?? OneOrdersModulePerPeer(worlds.Length)),
            CommandLogs = commandLogs,
        };

    // The same list of modules claimed by every peer, which is the claim a group of agreeing peers makes.
    private static IReadOnlyList<IModule>[] TheSameClaimPerPeer(int peerCount, IReadOnlyList<IModule> claim)
    {
        var claims = new IReadOnlyList<IModule>[peerCount];
        Array.Fill(claims, claim);
        return claims;
    }

    // A group of peers built and thrown away: for the tests that only want what building it refuses.
    private static void BuildPeers(int peerCount, IReadOnlyList<IReadOnlyList<IModule>> claims)
    {
        using var peers = new PeeredWorlds(
            peerCount, slotCount: 2, turnDelay: 2, recordsCommands: false, claims: claims);
    }

    // The one module every peer of these tests loads, which is the claim each peer makes at the start.
    private static IReadOnlyList<IModule>[] OneOrdersModulePerPeer(int peerCount)
    {
        var modules = new IReadOnlyList<IModule>[peerCount];
        for (var peer = 0; peer < peerCount; peer++)
        {
            modules[peer] = [new OrdersModule()];
        }

        return modules;
    }

    private static PeeredWorlds FourPeers(int slotCount, int turnDelay, bool recordsCommands = false) =>
        new(4, slotCount, turnDelay, recordsCommands);

    // The worlds, logs and job schedulers of a group of peers: one world of its own per peer, as a host
    // builds them, and the group over them.
    private sealed class PeeredWorlds : IDisposable
    {
        private readonly WorldHost[] _hosts;
        private readonly MemoryStream[] _logged;
        private readonly CommandLogWriter[]? _logs;

        internal PeeredWorlds(
            int peerCount,
            int slotCount,
            int turnDelay,
            bool recordsCommands,
            IReadOnlyList<IReadOnlyList<IModule>>? claims = null,
            WorldHost[]? hosts = null,
            int paddingBytes = 0)
        {
            _hosts = hosts ?? new WorldHost[peerCount];
            Worlds = new World[peerCount];
            _logged = new MemoryStream[recordsCommands ? peerCount : 0];
            _logs = recordsCommands ? new CommandLogWriter[peerCount] : null;
            try
            {
                for (var peer = 0; peer < peerCount; peer++)
                {
                    _hosts[peer] ??= new WorldHost();
                    Worlds[peer] = _hosts[peer].Build(new OrdersModule(paddingBytes));
                }

                for (var peer = 0; peer < _logged.Length; peer++)
                {
                    _logged[peer] = new MemoryStream();
                    _logs![peer] = Plays.LogWriter(_logged[peer]);
                }

                Group = Builder(Worlds, slotCount, turnDelay, _logs, claims).Build();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal World[] Worlds { get; }

        internal PeerGroup Group { get; }

        // Every peer's command log read back as lines of text, the logs flushed first.
        internal string[][] CommandsLogged()
        {
            var read = new string[_logged.Length][];
            for (var peer = 0; peer < read.Length; peer++)
            {
                _logs![peer].Dispose();
                read[peer] = Plays.CommandsLoggedIn(_logged[peer].ToArray());
            }

            return read;
        }

        public void Dispose()
        {
            for (var peer = 0; peer < _logged.Length; peer++)
            {
                _logs![peer]?.Dispose();
                _logged[peer]?.Dispose();
            }

            foreach (var host in _hosts)
            {
                host?.Dispose();
            }
        }
    }
}
