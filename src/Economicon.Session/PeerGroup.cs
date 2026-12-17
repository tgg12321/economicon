// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Net;
using Economicon.Sim;

namespace Economicon.Session;

/// <summary>
/// Several peers of one multiplayer game in one process: each plays a world of its own over one loopback
/// network, peer 0 gathers every turn and sends it to all of them, and no peer runs a tick before that
/// turn has arrived (design section 8). It is how a game, a test or a benchmark plays the many-peer path
/// without threads or sockets, so what one machine does and what four do is the same code.
/// </summary>
/// <remarks>
/// A player slot belongs to the peer its number falls on, <c>slot % PeerCount</c>, and only that peer
/// submits for it: round-robin so that every peer holds a slot whenever there are at least as many slots as
/// peers (work/m2-multi-peer-checks/progress.md, T1). Built by <see cref="PeerGroupBuilder"/>.
/// </remarks>
public sealed class PeerGroup
{
    /// <summary>The peer that gathers every turn and sends it to all of them.</summary>
    public const int OrderingPeer = 0;

    /// <summary>The fewest peers a group plays: one peer on its own is a <see cref="PlaySession"/>.</summary>
    public const int FewestPeers = 2;

    /// <summary>
    /// The most peers a group plays. Every peer but the one that orders the turns sends its claim before any
    /// of them is read, so the ordering peer's inbox has to hold them all at once: fifteen of the largest
    /// claim a peer may send (<c>SessionStartClaim.MostBytes</c> and a record header each) take about 553 KB
    /// of its 1 MiB (<see cref="Economicon.Net.LoopbackNetwork.DefaultInboxByteCapacity"/>), and more peers
    /// than this would fill it (work/m2-multi-peer-checks/progress.md, T4).
    /// </summary>
    public const int MostPeers = 16;

    private readonly PlaySession[] _peers;
    private readonly World[] _worlds;

    // Room from the start for every peer but the one they are compared against, so a checkpoint that finds a
    // mismatch allocates nothing on the tick path (.claude/rules/performance.md).
    private readonly List<PeerHashMismatch> _mismatches;

    internal PeerGroup(World[] worlds, PeerGroupBuilder setup)
    {
        RefuseLogsThatAreNotOnePerPeer(worlds.Length, setup);
        RefuseFingerprintsThatAreNotOnePerPeer(worlds.Length, setup);
        RefuseWorldsOfDifferentStores(worlds);
        RefuseWorldsOfDifferentCheckpointIntervals(worlds);
        RefuseWorldsRunningAnAuthorityTierSystem(worlds);
        RefuseWorldsHoldingDecimalNumbers(worlds);
        _worlds = worlds;
        _mismatches = new List<PeerHashMismatch>(worlds.Length - 1);
        SlotCount = setup.SlotCount;
        TurnDelay = setup.TurnDelay;
        ArgumentOutOfRangeException.ThrowIfLessThan(setup.TurnDelay, 1, nameof(setup));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            setup.TurnDelay, (int.MaxValue - PeerMessage.TurnHeaderBytes)
                / (PlaySessionBuilder.DefaultMessageByteLimit - PeerMessage.TurnHeaderBytes), nameof(setup));
        var commandCapacity = setup.TurnDelay * PlaySessionBuilder.DefaultGatheredCommandCapacity;
        var payloadCapacity = setup.TurnDelay * PlaySessionBuilder.DefaultGatheredPayloadByteCapacity;
        // All ticks in flight can be full. The transport must also carry the whole pending pile,
        // as PlaySession validates, even though a valid batch targets just one of those ticks.
        var messageByteLimit = (int)PeerMessage.LargestTurnBytesOfAPileOf(commandCapacity, payloadCapacity);
        var network = new LoopbackNetwork(
            worlds.Length,
            messageByteLimit,
            LoopbackNetwork.DefaultInboxByteCapacity);
        RefusePeersClaimingOtherContent(network, setup.Fingerprints, worlds[OrderingPeer].Tick);
        _peers = new PlaySession[worlds.Length];
        for (var peer = 0; peer < _peers.Length; peer++)
        {
            _peers[peer] = new PlaySessionBuilder(worlds[peer], network.PeerAt(peer))
            {
                SlotCount = setup.SlotCount,
                TurnDelay = setup.TurnDelay,
                CommandTypes = setup.CommandTypes,
                GatheredCommandCapacity = commandCapacity,
                GatheredPayloadByteCapacity = payloadCapacity,
                OrderingPeer = OrderingPeer,
                CommandLog = setup.CommandLogs?[peer],
            }.Build();
        }
    }

    /// <summary>How many peers play the game.</summary>
    public int PeerCount => _peers.Length;

    /// <summary>How many player slots the game holds, over every peer.</summary>
    public int SlotCount { get; }

    /// <summary>How many ticks ahead a submitted command targets: k of design section 8.</summary>
    public int TurnDelay { get; }

    /// <summary>
    /// How many checkpoints of the run every peer's store hashes have been compared at: the ticks a world of
    /// the group records every store's hash at (<see cref="World.CheckpointInterval"/>). A run whose
    /// <see cref="Mismatches"/> is empty held one world on every peer at this many ticks of it.
    /// </summary>
    public long CheckpointsCompared { get; private set; }

    /// <summary>
    /// Every peer whose world differs from the peer that gathers the turns, at the first checkpoint any peer
    /// differed at: empty while the peers agree. Later checkpoints are not compared, because every tick after
    /// a drift runs on the drifted state and would differ again (as a replay's differences are read,
    /// src/Economicon.Persistence/ReplayDifference.cs).
    /// </summary>
    public IReadOnlyList<PeerHashMismatch> Mismatches => _mismatches;

    /// <summary>The session <paramref name="peer"/> plays its own world in.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The group has no such peer.</exception>
    public PlaySession PeerAt(int peer)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(peer);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(peer, PeerCount);
        return _peers[peer];
    }

    /// <summary>The peer that holds <paramref name="playerSlot"/> and submits every command of it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The game has no such player slot.</exception>
    public int PeerOwning(int playerSlot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(playerSlot);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(playerSlot, SlotCount);
        return playerSlot % PeerCount;
    }

    /// <summary>
    /// Submits a command of <paramref name="type"/> from <paramref name="playerSlot"/> through the peer that
    /// holds that slot, which is the only peer a command of it may come from
    /// (<see cref="PlaySession.Submit"/>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The game has no such player slot.</exception>
    /// <exception cref="ArgumentException">
    /// The peers carry no such command type, or the payload is over the limit they were built with.
    /// </exception>
    public void Submit(int playerSlot, NamespacedId type, ReadOnlySpan<byte> payload) =>
        _peers[PeerOwning(playerSlot)].Submit(playerSlot, type, payload);

    /// <summary>
    /// Runs one tick on every peer: the peer that gathers writes the turn and sends it, and each peer runs
    /// that tick with the commands the turn carried. False means that turn has not been gathered and no peer
    /// ran a tick.
    /// </summary>
    /// <exception cref="ByteFormatException">A message a peer sent does not read as a command or a turn.</exception>
    /// <exception cref="InvalidOperationException">
    /// A peer waited on a turn the peer that gathers had already sent it, which no loopback network can
    /// meet: the engine is wrong, not a late peer.
    /// </exception>
    public bool TryAdvance()
    {
        var tick = _worlds[OrderingPeer].Tick;
        if (!_peers[OrderingPeer].TryAdvance())
        {
            return false;
        }

        for (var peer = 0; peer < _peers.Length; peer++)
        {
            if (peer != OrderingPeer && !_peers[peer].TryAdvance())
            {
                throw new InvalidOperationException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Peer {peer} waited on the turn for tick {_peers[peer].Tick}, which peer "
                    + $"{OrderingPeer} gathered and sent to every peer."));
            }
        }

        CompareTheStateHashesOf(tick);
        return true;
    }

    // Reads the hashes the worlds recorded in process rather than sending them as messages: a peer's trail
    // names every store it holds, which is what a mismatch report needs, and no new message kind is added to
    // the protocol for it (work/m2-multi-peer-checks/progress.md, T2).
    private void CompareTheStateHashesOf(long tick)
    {
        if (_mismatches.Count > 0 || tick % _worlds[OrderingPeer].CheckpointInterval != 0)
        {
            return;
        }

        CheckpointsCompared++;
        for (var peer = 0; peer < _worlds.Length; peer++)
        {
            if (peer != OrderingPeer && TheFirstStoreThatDiffers(peer, tick, out var mismatch))
            {
                _mismatches.Add(mismatch);
            }
        }
    }

    // Store by store rather than by the worlds' combined hashes: equal store hashes are an equal combined
    // hash, and the walk that finds they are equal is the walk that names the store when they are not.
    private bool TheFirstStoreThatDiffers(int peer, long tick, out PeerHashMismatch mismatch)
    {
        var ordering = _worlds[OrderingPeer].HashTrail;
        var trail = _worlds[peer].HashTrail;
        var ours = ordering.Count - ordering.StoreCount;
        var theirs = trail.Count - trail.StoreCount;
        for (var store = 0; store < ordering.StoreCount; store++)
        {
            var expected = ordering[ours + store];
            var found = trail[theirs + store];
            if (found.Hash != expected.Hash)
            {
                mismatch = new PeerHashMismatch(tick, peer, expected.Store, expected.Hash, found.Hash);
                return true;
            }
        }

        mismatch = default;
        return false;
    }

    // The comparison walks the peers' trails store by store, in the one order every world lists its stores
    // in, so a group of worlds holding other stores would compare one store against another. Which modules a
    // peer runs is checked where a session starts (T3); here it is the trails being readable side by side.
    private static void RefuseWorldsOfDifferentStores(World[] worlds)
    {
        var ordering = worlds[OrderingPeer];
        for (var peer = 0; peer < worlds.Length; peer++)
        {
            if (peer == OrderingPeer)
            {
                continue;
            }

            var theirs = worlds[peer];
            var shared = ordering.StoreCount < theirs.StoreCount ? ordering.StoreCount : theirs.StoreCount;
            for (var store = 0; store < shared; store++)
            {
                if (ordering.GetStore(store).Id != theirs.GetStore(store).Id)
                {
                    throw new ArgumentException(
                        string.Create(
                            CultureInfo.InvariantCulture,
                            $"The world of peer {peer} holds store '{theirs.GetStore(store).Id}' where the "
                            + $"world of peer {OrderingPeer} holds '{ordering.GetStore(store).Id}', so no "
                            + $"checkpoint of theirs could be compared store by store."),
                        nameof(worlds));
                }
            }

            if (ordering.StoreCount != theirs.StoreCount)
            {
                throw new ArgumentException(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"The world of peer {peer} holds {theirs.StoreCount} stores where the world of peer "
                        + $"{OrderingPeer} holds {ordering.StoreCount}, so no checkpoint of theirs could be "
                        + $"compared store by store."),
                    nameof(worlds));
            }
        }
    }

    // A checkpoint is the only tick a world writes its trail at, and the comparison reads each peer's last
    // StoreCount entries, so peers whose checkpoints fall on other ticks would have one peer's tick compared
    // against another's: two worlds that agree at every tick they both recorded would be reported as drifted.
    private static void RefuseWorldsOfDifferentCheckpointIntervals(World[] worlds)
    {
        var ordering = worlds[OrderingPeer];
        for (var peer = 0; peer < worlds.Length; peer++)
        {
            if (peer != OrderingPeer && worlds[peer].CheckpointInterval != ordering.CheckpointInterval)
            {
                throw new ArgumentException(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"The world of peer {peer} records its stores' hashes every "
                        + $"{worlds[peer].CheckpointInterval} ticks where the world of peer {OrderingPeer} "
                        + $"records them every {ordering.CheckpointInterval}, so a tick that is a checkpoint "
                        + $"of one is not a checkpoint of the other and no checkpoint of theirs could be "
                        + $"compared tick by tick."),
                    nameof(worlds));
            }
        }
    }

    // A tier A system's results hold on the one machine that ran them (design section 5), so a world running
    // one cannot be the world every peer of a lockstep game runs. Refused before the sessions are built, which
    // is before any peer could tick.
    private static void RefuseWorldsRunningAnAuthorityTierSystem(World[] worlds)
    {
        for (var peer = 0; peer < worlds.Length; peer++)
        {
            for (var system = 0; system < worlds[peer].SystemCount; system++)
            {
                if (worlds[peer].GetSystemTier(system) == SimTier.A)
                {
                    throw SessionStartRefusedException.OfASystemsTier(
                        peer, worlds[peer].GetSystem(system).ToString(), nameof(SimTier.A));
                }
            }
        }
    }

    // A world whose stores hold decimal numbers is single-machine by what it holds rather than by the tier
    // its systems come from, so it is refused even where every system is lockstep: its results hold on the
    // machine and build that computed them alone (design section 5).
    private static void RefuseWorldsHoldingDecimalNumbers(World[] worlds)
    {
        for (var peer = 0; peer < worlds.Length; peer++)
        {
            var held = worlds[peer].StoresOfDecimalNumbers;
            if (held.Length > 0)
            {
                throw SessionStartRefusedException.OfAStoreOfDecimalNumbers(peer, held[0].ToString());
            }
        }
    }

    // Every peer but the ordering one tells it what it loaded, and the ordering peer compares each claim with
    // its own: on a real network that is the only way it can know, and the message is read back under the
    // bounded reader just as it would be off a socket (design section 11). The claims are sent and taken out
    // of the inbox here, before the sessions exist, so no session ever meets a kind byte it does not know.
    private static void RefusePeersClaimingOtherContent(
        LoopbackNetwork network, IReadOnlyList<ContentFingerprint> fingerprints, long tick)
    {
        var ordering = fingerprints[OrderingPeer];
        var claim = new ByteWriter(PlaySessionBuilder.DefaultMessageByteLimit);
        for (var peer = 0; peer < fingerprints.Count; peer++)
        {
            if (peer != OrderingPeer)
            {
                SessionStartClaim.Write(claim, fingerprints[peer]);
                network.PeerAt(peer).Send(OrderingPeer, claim.Written);
            }
        }

        var inbox = network.PeerAt(OrderingPeer);
        var message = new byte[inbox.MessageByteLimit];
        while (inbox.TryReceive(message, out var fromPeer, out var byteCount))
        {
            SessionStartClaim.RefuseADifference(
                fromPeer, ordering, SessionStartClaim.Read(message.AsSpan(0, byteCount), fromPeer, tick));
        }
    }

    private static void RefuseFingerprintsThatAreNotOnePerPeer(int peerCount, PeerGroupBuilder setup)
    {
        if (setup.Fingerprints.Count != peerCount)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The group was given {setup.Fingerprints.Count} content fingerprints over {peerCount} "
                    + $"peers, and it takes one per peer: each peer claims what it loaded."),
                nameof(setup));
        }
    }

    private static void RefuseLogsThatAreNotOnePerPeer(int peerCount, PeerGroupBuilder setup)
    {
        if (setup.CommandLogs is { } logs && logs.Count != peerCount)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The group records {logs.Count} command logs over {peerCount} peers, and it takes "
                    + $"either none or one per peer."),
                nameof(setup));
        }
    }
}
