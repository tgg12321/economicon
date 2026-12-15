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

    private readonly PlaySession[] _peers;

    internal PeerGroup(World[] worlds, PeerGroupBuilder setup)
    {
        RefuseLogsThatAreNotOnePerPeer(worlds.Length, setup);
        SlotCount = setup.SlotCount;
        TurnDelay = setup.TurnDelay;
        var network = new LoopbackNetwork(
            worlds.Length,
            PlaySessionBuilder.DefaultMessageByteLimit,
            LoopbackNetwork.DefaultInboxByteCapacity);
        _peers = new PlaySession[worlds.Length];
        for (var peer = 0; peer < _peers.Length; peer++)
        {
            _peers[peer] = new PlaySessionBuilder(worlds[peer], network.PeerAt(peer))
            {
                SlotCount = setup.SlotCount,
                TurnDelay = setup.TurnDelay,
                CommandTypes = setup.CommandTypes,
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

        return true;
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
