// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.InteropServices;
using Economicon.Core;
using Economicon.Net;

namespace Economicon.Session;

/// <summary>
/// The peer that puts a tick's commands in one order for every peer: it keeps the commands it is sent for
/// ticks that have not come, and when a tick is to run it writes every command of that tick into one turn
/// message and sends it to every peer, itself included. Only the session whose own peer gathers has one; in a
/// game with several peers, exactly one of their sessions does (design section 8).
/// </summary>
/// <remarks>
/// A command it is sent is untrusted input: its type must be one this session carries, its slot one the
/// session holds, and its target tick a tick no turn has been gathered for yet. Anything else is a
/// <see cref="ByteFormatException"/>. Commands keep the order they arrived in: the world's command queue is
/// what applies (player slot, sequence) order, and the session never reorders.
/// </remarks>
internal sealed class OrderingPeer
{
    private readonly ITransport _transport;
    private readonly ulong[] _typeKeys;
    private readonly int _slotCount;
    private readonly int _turnDelay;
    private readonly int _payloadByteLimit;
    private readonly ByteWriter _turn;
    private readonly Gathered[] _commands;

    // The payloads the kept commands point into, packed to the front as commands leave: one capacity number
    // bounds them, the way Economicon.Sim's CommandQueue packs its own.
    private readonly byte[] _payloads;

    private int _count;
    private int _payloadTail;

    internal OrderingPeer(ITransport transport, PlaySessionBuilder setup, ulong[] typeKeys)
    {
        _transport = transport;
        _typeKeys = typeKeys;
        _slotCount = setup.SlotCount;
        _turnDelay = setup.TurnDelay;
        _payloadByteLimit = setup.CommandPayloadByteLimit;
        // Room from the start for the largest turn this peer can gather - the whole pile in one tick, which
        // PlaySession refuses to build a session for unless one message carries it - rather than growing
        // into it: a buffer a writer grows is a tick that allocates, and every tick gathers a turn
        // (.claude/rules/performance.md).
        var largestTurnBytes = (int)PeerMessage.LargestTurnBytesOfAPileOf(
            setup.GatheredCommandCapacity, setup.GatheredPayloadByteCapacity);
        _turn = new ByteWriter(largestTurnBytes, largestTurnBytes);
        _commands = new Gathered[setup.GatheredCommandCapacity];
        _payloads = new byte[setup.GatheredPayloadByteCapacity];
    }

    /// <summary>The last tick a turn was gathered for, or -1 before the first.</summary>
    internal long LastGatheredTurnTick { get; private set; } = -1;

    /// <summary>
    /// Keeps the command <paramref name="reader"/> stands at, its kind byte already read, until the tick it
    /// targets. <paramref name="fromPeer"/> names the sender in a refusal.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// The command does not read, or says something no command of this session can say.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// As many commands, or as many payload bytes, are kept as there is room for.
    /// </exception>
    internal void Keep(ref ByteReader reader, int fromPeer)
    {
        var typeKey = reader.ReadUInt64("command type");
        var playerSlot = reader.ReadInt32("player slot");
        var targetTick = reader.ReadInt64("target tick");
        var sequence = reader.ReadInt64("sequence");
        var payload = reader.ReadBlock("payload", _payloadByteLimit);
        reader.ExpectEnd();
        RefuseWhatNoCommandOfThisSessionSays(typeKey, playerSlot, targetTick, fromPeer);
        RefuseWhatThereIsNoRoomFor(payload.Length, fromPeer);

        payload.CopyTo(_payloads.AsSpan(_payloadTail));
        _commands[_count++] = new Gathered
        {
            TypeKey = typeKey,
            PlayerSlot = playerSlot,
            TargetTick = targetTick,
            Sequence = sequence,
            PayloadAt = _payloadTail,
            PayloadBytes = payload.Length,
        };
        _payloadTail += payload.Length;
    }

    /// <summary>
    /// Writes every command kept for <paramref name="tick"/> into that tick's turn and sends it to every
    /// peer. A tick with no commands is sent as an empty turn: with nothing on the wire a peer cannot tell
    /// "no commands this tick" from "the turn has not arrived", which is the whole of lockstep.
    /// </summary>
    internal void GatherAndSendTheTurnFor(long tick)
    {
        _turn.Clear();
        _turn.WriteByte(PeerMessage.TurnKind);
        _turn.WriteInt64(tick);
        _turn.WriteCount(CountFor(tick));
        for (var i = 0; i < _count; i++)
        {
            ref readonly var command = ref _commands[i];
            if (command.TargetTick != tick)
            {
                continue;
            }

            _turn.WriteUInt64(command.TypeKey);
            _turn.WriteInt32(command.PlayerSlot);
            _turn.WriteInt64(command.Sequence);
            _turn.WriteBlock(_payloads.AsSpan(command.PayloadAt, command.PayloadBytes));
        }

        DropTheCommandsOf(tick);
        LastGatheredTurnTick = tick;
        for (var peer = 0; peer < _transport.PeerCount; peer++)
        {
            _transport.Send(peer, _turn.Written);
        }
    }

    private static ByteFormatException Refusal(string what, string field, int fromPeer) =>
        new(
            string.Create(CultureInfo.InvariantCulture, $"A command peer {fromPeer} sent {what}."),
            PeerMessage.CommandHeaderBytes,
            field);

    private void RefuseWhatNoCommandOfThisSessionSays(
        ulong typeKey, int playerSlot, long targetTick, int fromPeer)
    {
        if (Array.BinarySearch(_typeKeys, typeKey) < 0)
        {
            throw Refusal(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"names the command type key {typeKey}, which no command type of this session has"),
                "command type",
                fromPeer);
        }

        if ((uint)playerSlot >= (uint)_slotCount)
        {
            throw Refusal(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"comes from player slot {playerSlot}, and the session holds {_slotCount} slots"),
                "player slot",
                fromPeer);
        }

        if (targetTick <= LastGatheredTurnTick)
        {
            throw Refusal(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"targets tick {targetTick}, and the turn for tick {LastGatheredTurnTick} was gathered "
                    + $"already"),
                "target tick",
                fromPeer);
        }

        // No peer in lockstep can target a tick further out than the turn delay reaches: it cannot have run a
        // tick whose turn this peer has not gathered, so the furthest it can be is one tick ahead of the turn
        // that comes next, plus k. The bound is what keeps the pile below bounded by the ticks in flight: a
        // peer could otherwise fill it with commands for a tick that never comes, and every tick after that
        // would walk over them.
        var furthestTick = LastGatheredTurnTick + 1 + _turnDelay;
        if (targetTick > furthestTick)
        {
            throw Refusal(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"targets tick {targetTick}, and the furthest tick a command can reach is {furthestTick}: "
                    + $"a turn delay of {_turnDelay} ticks past tick {LastGatheredTurnTick + 1}, the tick the "
                    + $"turn that comes next is for"),
                "target tick",
                fromPeer);
        }
    }

    private void RefuseWhatThereIsNoRoomFor(int payloadBytes, int fromPeer)
    {
        if (_count == _commands.Length)
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"The ordering peer holds the {_commands.Length} commands for ticks to come that it has room "
                + $"for, and peer {fromPeer} sent another."));
        }

        if (payloadBytes > _payloads.Length - _payloadTail)
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"The ordering peer holds {_payloadTail} of the {_payloads.Length} payload bytes of commands "
                + $"for ticks to come that it has room for, and peer {fromPeer} sent {payloadBytes} more."));
        }
    }

    private int CountFor(long tick)
    {
        var count = 0;
        for (var i = 0; i < _count; i++)
        {
            if (_commands[i].TargetTick == tick)
            {
                count++;
            }
        }

        return count;
    }

    // The commands of ticks still to come, and their payloads, packed to the front: what the turn took is
    // free again, so a session holding a tick's commands every tick never walks off the end.
    private void DropTheCommandsOf(long tick)
    {
        var kept = 0;
        var payloadTail = 0;
        for (var i = 0; i < _count; i++)
        {
            var command = _commands[i];
            if (command.TargetTick == tick)
            {
                continue;
            }

            _payloads.AsSpan(command.PayloadAt, command.PayloadBytes).CopyTo(_payloads.AsSpan(payloadTail));
            _commands[kept] = command with { PayloadAt = payloadTail };
            payloadTail += command.PayloadBytes;
            kept++;
        }

        _count = kept;
        _payloadTail = payloadTail;
    }

    // One command waiting for its tick: what it says, and where its payload sits in the shared bytes.
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Gathered
    {
        internal ulong TypeKey { get; init; }

        internal int PlayerSlot { get; init; }

        internal long TargetTick { get; init; }

        internal long Sequence { get; init; }

        internal int PayloadAt { get; init; }

        internal int PayloadBytes { get; init; }
    }
}
