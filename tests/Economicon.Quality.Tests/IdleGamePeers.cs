// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Cli;
using Economicon.Content;
using Economicon.Core;
using Economicon.Session;
using Economicon.Sim;
using IdleGame;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// Four peers of one idle game in one process, each with a world it loaded for itself and a bot of the
/// game's own playing the slot it holds. A bot reaches the game through <see cref="PlayerControls"/> and
/// nothing else, and those controls hand the command to the peer's session rather than into its world, so
/// every peer runs the tick with every peer's commands (design section 8).
/// </summary>
internal sealed class IdleGamePeers : IDisposable
{
    /// <summary>How many peers play, and so how many player slots the game holds: one each.</summary>
    internal const int Peers = 4;

    /// <summary>
    /// How many ticks a run of the peers plays: long enough for the game's chain to run all the way through,
    /// so the run has sold goods and earned coins by the end, and for the random bots to have asked for every
    /// command the game takes, and for rows no content holds, hundreds of times over.
    /// </summary>
    internal const int TicksOfARun = 1_000;

    /// <summary>
    /// How many ticks ahead a command applies. Two is the least a game of several machines plays at: one
    /// tick for the turn to reach the peer that gathers and one for it to come back.
    /// </summary>
    private const int TurnDelay = 2;

    private readonly ModdedWorld[] _peers = new ModdedWorld[Peers];
    private readonly Action[] _play = new Action[Peers];
    private readonly long[] _refused = new long[Peers];

    /// <summary>Opens <paramref name="packFolders"/> once per peer and starts the game.</summary>
    internal IdleGamePeers(string[] packFolders)
    {
        var worlds = new World[Peers];
        var fingerprints = new ContentFingerprint[Peers];
        for (var peer = 0; peer < Peers; peer++)
        {
            _peers[peer] = new ModdedWorld(packFolders);
            worlds[peer] = _peers[peer].World;
            fingerprints[peer] = _peers[peer].Fingerprint;
        }

        Group = new PeerGroupBuilder(worlds)
        {
            SlotCount = Peers,
            TurnDelay = TurnDelay,
            CommandTypes = OnePlayerSession.CommandTypesOf(worlds[PeerGroup.OrderingPeer]),
            Fingerprints = fingerprints,
        }.Build();

        for (var peer = 0; peer < Peers; peer++)
        {
            // Peer p holds slot p, and a session takes a slot's commands from that peer alone
            // (PeerGroup.PeerOwning), so each bot plays the slot of the peer whose world it reads.
            Assert.That(Group.PeerOwning(peer), Is.EqualTo(peer));
            var controls = new PlayerControls(
                (type, playerSlot, payload) => Group.Submit(playerSlot, type, payload),
                peer);

            // Both of the game's bots play, on peers either side of each other: the greedy one builds the run
            // up, and the random one asks for rows no content holds, so the peers have to agree on what the
            // game refuses as well as on what it does.
            _play[peer] = peer % 2 == 0
                ? new GreedyBot(worlds[peer], _peers[peer].Defs, controls).Play
                : new RandomBot(worlds[peer], _peers[peer].Defs, controls).Play;
        }
    }

    /// <summary>The group the four peers play in, which compares their stores at every checkpoint.</summary>
    internal PeerGroup Group { get; }

    /// <summary>The content the peers loaded, which every one of them loaded for itself.</summary>
    internal DefDatabase Defs => _peers[PeerGroup.OrderingPeer].Defs;

    /// <summary>The world <paramref name="peer"/> plays, for a test that reads or drifts it.</summary>
    internal World WorldOf(int peer) => _peers[peer].World;

    /// <summary>The state every store of <paramref name="peer"/>'s world adds up to.</summary>
    internal ulong HashOf(int peer) => _peers[peer].World.FinalStateHash();

    /// <summary>
    /// How many commands the ticks <paramref name="peer"/> has run refused in all. A command the group
    /// carried reaches every peer, so a run where the bots' commands never left their own peer is a run
    /// where only one peer ever refused anything.
    /// </summary>
    internal long RefusalsOf(int peer) => _refused[peer];

    /// <summary>What the run has earned over every good, as <paramref name="peer"/>'s ledger holds it.</summary>
    internal long EarnedBy(int peer)
    {
        var sales = (TableStore)_peers[peer].World.GetStore(IdleModule.Sales);
        var earned = 0L;
        var coins = sales.Read<long>(IdleModule.EarnedCoins);
        for (var good = 0; good < coins.Length; good++)
        {
            earned += coins[good];
        }

        return earned;
    }

    /// <summary>
    /// Every peer's bot sends this tick's commands, and the group runs the tick on all of them. False means
    /// the turn for it had not been gathered and nothing ran, which no loopback group ever reports: it is
    /// returned rather than claimed here so that an allocation case can call this and allocate nothing.
    /// </summary>
    internal bool PlayOneTick()
    {
        foreach (var play in _play)
        {
            play();
        }

        if (!Group.TryAdvance())
        {
            return false;
        }

        for (var peer = 0; peer < Peers; peer++)
        {
            _refused[peer] += _peers[peer].World.RejectedCommandCount;
        }

        return true;
    }

    /// <summary>Plays <paramref name="ticks"/> ticks of the game on all four peers.</summary>
    internal void Play(int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            Assert.That(PlayOneTick(), Is.True, "the turn for a tick of a loopback group never arrives late");
        }
    }

    /// <summary>The row the load numbers <paramref name="good"/> as, which is how a command names it.</summary>
    internal int RowOfGood(NamespacedId good)
    {
        var goods = Defs.AllOf<GoodDef>();
        for (var row = 0; row < goods.Length; row++)
        {
            if (goods[row].Id == good)
            {
                return row;
            }
        }

        throw new InvalidOperationException($"The loaded content holds no good called '{good}'.");
    }

    public void Dispose()
    {
        foreach (var peer in _peers)
        {
            peer.Dispose();
        }
    }
}
