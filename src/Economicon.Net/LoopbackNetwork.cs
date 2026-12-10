// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Net;

/// <summary>
/// Every peer's inbox, in one process, with no thread of its own: a send copies the message into the
/// receiving peer's inbox on the sending peer's thread, and the message is delivered when that peer polls
/// <see cref="ITransport.TryReceive"/>. A single-player session is one peer of a loopback network, so its
/// commands and turns cross the same bytes several peers will cross (design section 8).
/// </summary>
/// <remarks>
/// Two networks in one process share nothing: everything is held by the object the host built, so a test or a
/// game may run as many as it likes side by side.
/// </remarks>
public sealed class LoopbackNetwork
{
    /// <summary>
    /// 65,536 bytes: as many payload bytes as a world's command queue holds at once by default
    /// (Economicon.Sim's WorldBuilder), so one turn can carry a queue's worth of commands. A host whose
    /// transport cannot carry that much - a datagram holds 65,507 bytes over IPv4 - passes in its own.
    /// </summary>
    public const int DefaultMessageByteLimit = 65_536;

    /// <summary>
    /// 1 MiB a peer: room for a tick whose command queue is full (4,096 commands at about 41 bytes a command
    /// message) with room over, so a peer that falls a tick behind still takes its messages and a peer that
    /// has stopped polling is refused rather than growing without bound.
    /// </summary>
    public const int DefaultInboxByteCapacity = 1024 * 1024;

    private readonly Inbox[] _inboxes;
    private readonly ITransport[] _peers;

    /// <summary>
    /// Connects <paramref name="peerCount"/> peers, each with an inbox of
    /// <paramref name="inboxByteCapacity"/> bytes for the messages it has not polled for yet, carrying
    /// messages of up to <paramref name="messageByteLimit"/> bytes. Every byte the network needs is taken
    /// here, so nothing allocates once it is built.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// There is no peer, no byte to a message, or no room in an inbox for one message of the limit.
    /// </exception>
    public LoopbackNetwork(int peerCount, int messageByteLimit, int inboxByteCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(peerCount, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(messageByteLimit, 1);
        var leastCapacity = Inbox.LeastCapacityFor(messageByteLimit);
        if (inboxByteCapacity < leastCapacity)
        {
            throw new ArgumentOutOfRangeException(
                nameof(inboxByteCapacity),
                inboxByteCapacity,
                $"An inbox that is to hold one message of {Number(messageByteLimit)} bytes takes "
                + $"{Number(leastCapacity)} bytes, the message with the length and the sender kept beside it.");
        }

        _inboxes = new Inbox[peerCount];
        _peers = new ITransport[peerCount];
        for (var peer = 0; peer < peerCount; peer++)
        {
            _inboxes[peer] = new Inbox(peer, inboxByteCapacity, messageByteLimit);
            _peers[peer] = new LoopbackPeer(this, peer);
        }

        MessageByteLimit = messageByteLimit;
    }

    private int PeerCount => _inboxes.Length;

    private int MessageByteLimit { get; }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>The view of the network that peer <paramref name="peer"/> sends and receives through.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The network has no such peer.</exception>
    public ITransport PeerAt(int peer)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(peer);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(peer, PeerCount);
        return _peers[peer];
    }

    // One peer's view: it knows its own number, and the network holds every peer's inbox.
    private sealed class LoopbackPeer(LoopbackNetwork network, int peer) : ITransport
    {
        public int PeerCount => network.PeerCount;

        public int LocalPeer => peer;

        public int MessageByteLimit => network.MessageByteLimit;

        public void Send(int toPeer, ReadOnlySpan<byte> message)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(toPeer);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(toPeer, network.PeerCount);
            network._inboxes[toPeer].Put(peer, message);
        }

        public bool TryReceive(Span<byte> into, out int fromPeer, out int byteCount) =>
            network._inboxes[peer].TryTake(into, out fromPeer, out byteCount);
    }
}
