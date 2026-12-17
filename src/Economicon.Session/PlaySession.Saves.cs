// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Persistence;

namespace Economicon.Session;

/// <summary>
/// How a session's own state goes into a save and comes back out of one. The world's snapshot carries the
/// world; what is left over is the session's: the next sequence number of every slot, the turn this peer was
/// sent and has not run, and the commands the peer that gathers was sent for ticks that have not come. A save
/// is taken between ticks, so a session that has gathered the turn of the tick it has not run refuses: that
/// turn is already on the wire and no save can hold it.
/// </summary>
public sealed partial class PlaySession
{
    /// <summary>
    /// The session's state as a save holds it, to hand to <see cref="SaveContents.Session"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// This session gathers turns and has already gathered the turn of the tick the world has not run. That
    /// turn went to the peers and is not in the save, and a session restored from the save would gather the
    /// same tick a second time. Run the tick (<see cref="TryAdvance"/>) and save after it.
    /// </exception>
    public SaveSession StateToSave()
    {
        RefuseASaveOfASessionPastTheTickItHasNotRun();
        var saved = new SaveSession(_nextSequence, _turn.AsSpan(0, _turnByteCount));
        _ordering?.AddKeptCommandsTo(saved);
        return saved;
    }

    /// <summary>
    /// Takes the state in <paramref name="saved"/> back: the slots' next sequence numbers, the turn that was
    /// waiting, and the commands kept for ticks to come. The session must already hold the world the save was
    /// taken of, and a save is untrusted input: its commands are judged the way a peer's are, and a save this
    /// session cannot take back is refused whole, before any of it is taken, the way a refused restore leaves
    /// a world's stores where they were.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The save was taken of a session with a different number of slots, its turn is longer than this
    /// session's transport carries, it holds commands for ticks to come and this session does not gather
    /// turns, or it holds more of them than this session has room for.
    /// </exception>
    /// <exception cref="Core.ByteFormatException">
    /// A command in the save names a type this session does not carry, a slot it does not hold, or a tick it
    /// cannot gather a turn for.
    /// </exception>
    public void RestoreFrom(SaveSession saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        RefuseASaveThisSessionCannotTakeBack(saved);

        // The commands first: it is the part that is judged against this session, so a save it refuses is
        // refused with the sequence numbers and the turn still as they were.
        // The last gathered turn is not in the save; a save is taken between ticks, where the turn of the
        // tick to run has not been gathered yet (StateToSave is what keeps that true), so the last one
        // gathered is the tick before the world's.
        _ordering?.TakeBack(saved, _world.Tick - 1);

        for (var slot = 0; slot < SlotCount; slot++)
        {
            _nextSequence[slot] = saved.NextSequenceFor(slot);
        }

        saved.Turn.CopyTo(_turn);
        _turnByteCount = saved.Turn.Length;
        WaitingOnTurnForTick = -1;
    }

    private void RefuseASaveOfASessionPastTheTickItHasNotRun()
    {
        if (_ordering is { } ordering && ordering.LastGatheredTurnTick >= _world.Tick)
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"This session has gathered the turn for tick {ordering.LastGatheredTurnTick} and the world "
                + $"has not run it. That turn is with the peers and no save holds it; run the tick and save "
                + $"after it."));
        }
    }

    private void RefuseASaveThisSessionCannotTakeBack(SaveSession saved)
    {
        if (saved.SlotCount != SlotCount)
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"The save was taken of a session of {saved.SlotCount} player "
                + $"{(saved.SlotCount == 1 ? "slot" : "slots")} and this one holds {SlotCount}."));
        }

        if (saved.Turn.Length > _turn.Length)
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"The save holds a turn of {saved.Turn.Length} bytes and this session's transport carries "
                + $"{_turn.Length} at a time."));
        }

        if (saved.CommandCount > 0 && _ordering is null)
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"The save holds {saved.CommandCount} commands for ticks to come, gathered by the peer that "
                + $"orders them, and this session does not gather turns."));
        }
    }
}
