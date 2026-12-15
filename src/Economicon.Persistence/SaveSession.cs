// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// The state of the session that was playing the saved world: the next command sequence number of every
/// player slot, and the turn this peer was sent and has not yet run. A save of a world nobody was playing
/// has none of this.
/// </summary>
/// <remarks>
/// A value, not a session: <c>Economicon.Persistence</c> sits below <c>Economicon.Session</c> and names
/// nothing in it, so the session hands its state over as these numbers and takes them back the same way.
/// The commands already received for ticks not yet run are not here - the world snapshot carries them, and
/// a second copy could disagree with it.
/// </remarks>
public sealed class SaveSession
{
    private readonly long[] _nextSequence;
    private readonly byte[] _turn;

    /// <summary>
    /// The session's state, copied so that nothing the caller does afterwards reaches a save.
    /// </summary>
    /// <param name="nextSequencePerSlot">
    /// The sequence number each player slot's next command takes, one per slot in slot order.
    /// </param>
    /// <param name="turn">
    /// The turn this peer was sent and has not yet run, as the ordering peer handed it over; empty where
    /// the peer is waiting for one.
    /// </param>
    public SaveSession(ReadOnlySpan<long> nextSequencePerSlot, ReadOnlySpan<byte> turn)
    {
        _nextSequence = nextSequencePerSlot.ToArray();
        _turn = turn.ToArray();
    }

    /// <summary>How many player slots the session was playing with.</summary>
    public int SlotCount => _nextSequence.Length;

    /// <summary>The turn this peer was sent and had not yet run.</summary>
    public ReadOnlySpan<byte> Turn => _turn;

    /// <summary>The sequence number <paramref name="playerSlot"/>'s next command takes.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such slot.</exception>
    public long NextSequenceFor(int playerSlot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(playerSlot);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(playerSlot, _nextSequence.Length);
        return _nextSequence[playerSlot];
    }
}
