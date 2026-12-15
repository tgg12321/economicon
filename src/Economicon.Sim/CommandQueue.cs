// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Sim;

/// <summary>
/// The commands of one world that wait for their tick, kept in the order they apply: by target tick, then
/// player slot, then sequence (design section 4.7), whatever order they were submitted in. Every array is
/// taken once, from the capacities the world was built with, so submitting and applying allocate nothing.
/// </summary>
/// <remarks>
/// The layout is work/m2-commands-events/progress.md, T1, "A2": a command sits in a fixed slot, and one array
/// of slot numbers is kept sorted in apply order. That one invariant gives the order, the refusal of a
/// duplicate (the binary search that finds a command's place finds it), a tick's commands (the front of the
/// array) and the read-back (a walk).
/// </remarks>
internal sealed class CommandQueue
{
    private readonly QueuedCommand[] _slots;

    // A stack of the slot numbers no command is in: the first (capacity - Count) entries are the free ones.
    private readonly int[] _free;

    // The slot numbers of the queued commands, in apply order.
    private readonly int[] _inApplyOrder;

    private readonly int _payloadByteLimit;

    // The payloads, each where its command says. A payload is appended at the tail; when the tail cannot take
    // one that the capacity still can, the queued payloads are packed into the spare array and the two swap.
    private byte[] _payloads;
    private byte[] _spare;
    private int _payloadTail;
    private int _queuedPayloadBytes;

    internal CommandQueue(int commandCapacity, int payloadByteCapacity, int payloadByteLimit)
    {
        _slots = new QueuedCommand[commandCapacity];
        _free = new int[commandCapacity];
        _inApplyOrder = new int[commandCapacity];
        _payloads = new byte[payloadByteCapacity];
        _spare = new byte[payloadByteCapacity];
        _payloadByteLimit = payloadByteLimit;
        for (var slot = 0; slot < commandCapacity; slot++)
        {
            _free[slot] = slot;
        }
    }

    /// <summary>How many commands are queued.</summary>
    internal int Count { get; private set; }

    /// <summary>How many commands the queue has room for: what the world was built with.</summary>
    internal int Capacity => _slots.Length;

    /// <summary>How many payload bytes it has room for, over every command queued at once.</summary>
    internal int PayloadByteCapacity => _payloads.Length;

    /// <summary>The most payload bytes one command of this world may carry.</summary>
    internal int PayloadByteLimit => _payloadByteLimit;

    /// <summary>The command at <paramref name="index"/> in apply order, its payload over the queue's own bytes.</summary>
    internal Command this[int index]
    {
        get
        {
            ref readonly var queued = ref _slots[_inApplyOrder[index]];
            return new Command(
                queued.Type,
                queued.PlayerSlot,
                queued.TargetTick,
                queued.Sequence,
                _payloads.AsSpan(queued.PayloadOffset, queued.PayloadLength));
        }
    }

    /// <summary>Queues a copy of <paramref name="command"/> at its place in apply order.</summary>
    /// <exception cref="ArgumentException">
    /// The payload is over the limit a command may carry, or a command with the same target tick, player
    /// slot and sequence is queued already.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The queue holds as many commands, or as many payload bytes, as it has room for.
    /// </exception>
    internal void Submit(in Command command)
    {
        var place = PlaceOf(in command, out var taken);
        RefuseWhatTheQueueCannotTake(in command, taken);

        var slot = _free[_slots.Length - Count - 1];
        _slots[slot] = new QueuedCommand
        {
            TargetTick = command.TargetTick,
            Sequence = command.Sequence,
            PlayerSlot = command.PlayerSlot,
            PayloadOffset = Keep(command.Payload),
            PayloadLength = command.Payload.Length,
            Type = command.Type,
        };

        // Every command that applies after the new one moves one place up: 4 bytes each, and none at all for
        // a host that submits in apply order.
        Array.Copy(_inApplyOrder, place, _inApplyOrder, place + 1, Count - place);
        _inApplyOrder[place] = slot;
        Count++;
    }

    /// <summary>
    /// Takes every queued command off the queue: what a restore does before it queues the saved world's
    /// commands, so the loaded world waits for exactly those (<see cref="World.Restore(ISavedWorldState)"/>).
    /// </summary>
    internal void Clear() => RemoveFirst(Count);

    /// <summary>Takes the first <paramref name="count"/> commands in apply order off the queue.</summary>
    internal void RemoveFirst(int count)
    {
        for (var i = 0; i < count; i++)
        {
            var slot = _inApplyOrder[i];
            _queuedPayloadBytes -= _slots[slot].PayloadLength;
            _free[_slots.Length - Count + i] = slot;
        }

        Array.Copy(_inApplyOrder, count, _inApplyOrder, 0, Count - count);
        Count -= count;
    }

    // A binary search over the commands in apply order: where the command goes, and whether a queued command
    // has that place already.
    private int PlaceOf(in Command command, out bool taken)
    {
        var low = 0;
        var high = Count;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            var order = _slots[_inApplyOrder[middle]].CompareTo(
                command.TargetTick, command.PlayerSlot, command.Sequence);
            if (order == 0)
            {
                taken = true;
                return middle;
            }

            if (order < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        taken = false;
        return low;
    }

    private void RefuseWhatTheQueueCannotTake(in Command command, bool taken)
    {
        if (command.Payload.Length > _payloadByteLimit)
        {
            throw new ArgumentException(
                $"{Named(in command)} has a payload of {Number(command.Payload.Length)} bytes, over the limit of "
                + $"{Number(_payloadByteLimit)} bytes a command of this world may carry.",
                nameof(command));
        }

        if (taken)
        {
            throw new ArgumentException(
                $"{Named(in command)} is refused: a command from that player slot with that sequence is "
                + "already queued for that tick.",
                nameof(command));
        }

        if (Count == _slots.Length)
        {
            throw new InvalidOperationException(
                $"{Named(in command)} is refused: the world's command queue is full, with {Number(Count)} "
                + "commands queued, which is its capacity.");
        }

        if (command.Payload.Length > _payloads.Length - _queuedPayloadBytes)
        {
            throw new InvalidOperationException(
                $"{Named(in command)} is refused: its payload of {Number(command.Payload.Length)} bytes does "
                + $"not fit the world's command queue, which holds {Number(_queuedPayloadBytes)} of the "
                + $"{Number(_payloads.Length)} payload bytes that are its capacity.");
        }
    }

    // Copies the payload into the queue's bytes and gives where it starts.
    private int Keep(ReadOnlySpan<byte> payload)
    {
        if (payload.Length > _payloads.Length - _payloadTail)
        {
            PackThePayloads();
        }

        var offset = _payloadTail;
        payload.CopyTo(_payloads.AsSpan(offset));
        _payloadTail += payload.Length;
        _queuedPayloadBytes += payload.Length;
        return offset;
    }

    // The queued payloads, copied in apply order to the start of the spare array, which then becomes the
    // queue's bytes: what the commands that have left took up is free again at the tail.
    private void PackThePayloads()
    {
        var tail = 0;
        for (var i = 0; i < Count; i++)
        {
            ref var queued = ref _slots[_inApplyOrder[i]];
            _payloads.AsSpan(queued.PayloadOffset, queued.PayloadLength).CopyTo(_spare.AsSpan(tail));
            queued.PayloadOffset = tail;
            tail += queued.PayloadLength;
        }

        (_payloads, _spare) = (_spare, _payloads);
        _payloadTail = tail;
    }

    private static string Named(in Command command) =>
        $"The command of type '{command.Type}' from player slot {Number(command.PlayerSlot)} with sequence "
        + $"{Number(command.Sequence)} for tick {Number(command.TargetTick)}";

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
