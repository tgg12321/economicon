// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Net;

namespace Economicon.Session.Tests;

/// <summary>
/// One peer's view of a loopback network with the turns held back: while it holds, a turn sent to this peer
/// stays in hand and a poll answers nothing, as a turn that has not crossed a network yet does. Commands go
/// on being delivered, so what is held back is the turn and nothing else. Released, the turn held is the
/// first thing the peer is given.
/// </summary>
/// <remarks>
/// A fake at the network boundary, which is where a test may have one (the tests rule): the session under it
/// gathers, sends and reads its turns for real, and only their arrival is the test's to choose.
/// </remarks>
internal sealed class HeldTransport(ITransport peer) : ITransport
{
    private readonly byte[] _held = new byte[peer.MessageByteLimit];

    private int _heldByteCount;
    private int _heldFromPeer = -1;

    public int PeerCount => peer.PeerCount;

    public int LocalPeer => peer.LocalPeer;

    public int MessageByteLimit => peer.MessageByteLimit;

    /// <summary>Whether a turn sent to this peer is held back instead of delivered.</summary>
    internal bool HoldsTheTurn { get; set; }

    public void Send(int toPeer, ReadOnlySpan<byte> message) => peer.Send(toPeer, message);

    public bool TryReceive(Span<byte> into, out int fromPeer, out int byteCount)
    {
        if (_heldByteCount > 0)
        {
            return HoldsTheTurn
                ? NothingWaiting(out fromPeer, out byteCount)
                : TheHeldTurn(into, out fromPeer, out byteCount);
        }

        if (!peer.TryReceive(into, out fromPeer, out byteCount))
        {
            return false;
        }

        if (!HoldsTheTurn || into[0] != Plays.TurnKind)
        {
            return true;
        }

        into[..byteCount].CopyTo(_held);
        _heldByteCount = byteCount;
        _heldFromPeer = fromPeer;
        return NothingWaiting(out fromPeer, out byteCount);
    }

    private static bool NothingWaiting(out int fromPeer, out int byteCount)
    {
        fromPeer = -1;
        byteCount = 0;
        return false;
    }

    private bool TheHeldTurn(Span<byte> into, out int fromPeer, out int byteCount)
    {
        _held.AsSpan(0, _heldByteCount).CopyTo(into);
        fromPeer = _heldFromPeer;
        byteCount = _heldByteCount;
        _heldByteCount = 0;
        return true;
    }
}
