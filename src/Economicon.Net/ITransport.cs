// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Net;

/// <summary>
/// One peer's view of the network: byte messages to numbered peers, each delivered when its receiver polls
/// for it. A session sends its commands and its turns through this and nothing else, so a single-player run
/// over <see cref="LoopbackNetwork"/> takes the path peers take (design section 8).
/// </summary>
/// <remarks>
/// Byte messages rather than typed ones, and a poll rather than a callback, because a tick is gated by its
/// turn's arrival: the session has to be able to ask whether the turn is here and report that it is waiting.
/// A stream transport (TCP, design section 13) implements this by framing a length and the bytes under
/// <see cref="Send"/>; the reverse would push framing into the session and into every transport after it.
/// The shapes and their sources are in work/m2-play-sessions/progress.md (T1).
/// </remarks>
public interface ITransport
{
    /// <summary>How many peers the network holds; a peer is numbered from 0 to one less than this.</summary>
    public int PeerCount { get; }

    /// <summary>The number of the peer whose view this is.</summary>
    public int LocalPeer { get; }

    /// <summary>The most bytes one message may carry, which the host that built the network passed in.</summary>
    public int MessageByteLimit { get; }

    /// <summary>Sends a copy of <paramref name="message"/> to <paramref name="toPeer"/>, which may be this peer.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The network has no such peer.</exception>
    /// <exception cref="ArgumentException">The message is over <see cref="MessageByteLimit"/>.</exception>
    /// <exception cref="InvalidOperationException">The receiving peer holds as many unpolled bytes as it has room for.</exception>
    public void Send(int toPeer, ReadOnlySpan<byte> message);

    /// <summary>
    /// Takes the message this peer has waited longest for into <paramref name="into"/> and reports the peer
    /// that sent it and how many bytes it holds. False when nothing is waiting, and then
    /// <paramref name="fromPeer"/> is -1 and <paramref name="byteCount"/> is 0.
    /// </summary>
    /// <exception cref="ArgumentException">The waiting message does not fit <paramref name="into"/>.</exception>
    public bool TryReceive(Span<byte> into, out int fromPeer, out int byteCount);
}
