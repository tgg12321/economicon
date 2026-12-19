// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.InteropServices;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// The state of the session that was playing the saved world: the next command sequence number of every
/// player slot, the turn this peer was sent and has not yet run, and the commands the peer that gathers was
/// sent for ticks that have not come. A save of a world nobody was playing has none of this.
/// </summary>
/// <remarks>
/// A value, not a session: <c>Economicon.Persistence</c> sits below <c>Economicon.Session</c> and names
/// nothing in it, so the session hands its state over as these numbers and takes them back the same way.
/// <para>
/// The commands have to be here, and are not a second copy of anything the world snapshot holds: a turn puts
/// every command of a tick into the world's queue at that tick, so a world played in a session never has a
/// command for a tick to come in its queue, while the peer that gathers holds every command already sent for
/// one. A command that has left a player's session and not yet reached the peer that gathers is in neither,
/// and no save holds it; a host saves between ticks, where it has none in flight.
/// </para>
/// </remarks>
public sealed class SaveSession : ISavedCommandsToCome
{
    private readonly long[] _nextSequence;
    private readonly byte[] _turn;
    private readonly List<SnapshotCommand> _commands = [];
    private readonly List<byte> _payloads = [];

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

    /// <summary>How many commands for ticks still to come the session was holding.</summary>
    public int CommandCount => _commands.Count;

    /// <summary>The sequence number <paramref name="playerSlot"/>'s next command takes.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such slot.</exception>
    public long NextSequenceFor(int playerSlot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(playerSlot);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(playerSlot, _nextSequence.Length);
        return _nextSequence[playerSlot];
    }

    /// <summary>
    /// Keeps <paramref name="command"/> as one the session had been sent for a tick it has not run, payload
    /// and all, in the order the session holds it in.
    /// </summary>
    public void Add(in Command command)
    {
        _commands.Add(new SnapshotCommand
        {
            Type = command.Type,
            PlayerSlot = command.PlayerSlot,
            TargetTick = command.TargetTick,
            Sequence = command.Sequence,
            PayloadOffset = _payloads.Count,
            PayloadLength = command.Payload.Length,
        });
        _payloads.AddRange(command.Payload);
    }

    /// <summary>The command at <paramref name="at"/> of the ones kept, in the order they were added.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The session holds no such command.</exception>
    public Command GetCommand(int at)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(at);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(at, _commands.Count);
        var command = _commands[at];
        return new Command(
            command.Type,
            command.PlayerSlot,
            command.TargetTick,
            command.Sequence,
            CollectionsMarshal.AsSpan(_payloads).Slice(command.PayloadOffset, command.PayloadLength));
    }

    // A load rewrites turn payloads only after all references have passed the missing-content check.
    internal void ReplaceTurnPayload(int offset, ReadOnlySpan<byte> payload) =>
        payload.CopyTo(_turn.AsSpan(offset, payload.Length));

    /// <inheritdoc/>
    /// <remarks>
    /// What a load puts the content references of these commands on this run's numbering with: the session
    /// this gives back to a host is the save's own, so what is rewritten here is never a running game's.
    /// </remarks>
    public void ReplacePayload(int at, ReadOnlySpan<byte> payload)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(at);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(at, _commands.Count);
        var command = _commands[at];
        if (payload.Length != command.PayloadLength)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A command's payload of {command.PayloadLength} bytes was given {payload.Length} bytes "
                    + $"to hold instead: a payload is replaced by the same bytes read another way, not by "
                    + $"other bytes."),
                nameof(payload));
        }

        payload.CopyTo(CollectionsMarshal.AsSpan(_payloads).Slice(command.PayloadOffset, payload.Length));
    }
}
