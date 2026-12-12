// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Session;

/// <summary>
/// How a session reads what its peers send it. A command or a turn off the transport is untrusted input
/// (design section 8): it is read with <see cref="ByteReader"/> under the payload limit the host passed in,
/// every number it carries is judged against what the session holds, and a message that says anything else is
/// a <see cref="ByteFormatException"/> and never another exception. A turn is read whole before any of it
/// reaches the world, so a refused one leaves the world where it was.
/// </summary>
public sealed partial class PlaySession
{
    // Takes messages off the transport until there are none or a turn is reached. Commands go to the
    // ordering peer's pile; the turn is kept whole and whatever was sent behind it stays in the inbox, so
    // the order a sender sent its messages in survives.
    private void ReceiveUpToATurn()
    {
        while (_turnByteCount == 0 && _transport.TryReceive(_received, out var fromPeer, out var byteCount))
        {
            var reader = new ByteReader(_received.AsSpan(0, byteCount));
            var kind = reader.ReadByte("message kind");
            switch (kind)
            {
                case PeerMessage.TurnKind:
                    _received.AsSpan(0, byteCount).CopyTo(_turn);
                    _turnByteCount = byteCount;
                    break;
                case PeerMessage.CommandKind when _ordering is { } ordering:
                    ordering.Keep(ref reader, fromPeer);
                    break;
                case PeerMessage.CommandKind:
                    throw new ByteFormatException(
                        string.Create(
                            CultureInfo.InvariantCulture,
                            $"Peer {fromPeer} sent a command to peer {_transport.LocalPeer}, and peer "
                            + $"{_orderingPeer} is the one that gathers the turns."),
                        0,
                        "message kind");
                default:
                    throw new ByteFormatException(
                        string.Create(
                            CultureInfo.InvariantCulture,
                            $"Peer {fromPeer} sent peer {_transport.LocalPeer} a message of kind {kind}, "
                            + $"which is neither a command nor a turn."),
                        0,
                        "message kind");
            }
        }
    }

    // The whole of the turn read and judged before any of it reaches the world, so a turn no peer could have
    // sent leaves the world where it was rather than holding a piece of one (design section 8). It costs a
    // second read of a message that is already in hand, and nothing is allocated either time.
    private void RefuseATurnNoPeerSent(long tick, int turnBytes)
    {
        var reader = ReaderOfTheTurn(tick, turnBytes, out var count);
        Array.Fill(_lastSequenceInTurn, NoCommandYet);
        for (var i = 0; i < count; i++)
        {
            var at = turnBytes - reader.Remaining;
            TypeOf(reader.ReadUInt64("command type"), at);
            var playerSlot = SlotIn(reader.ReadInt32("player slot"), at);
            RefuseASequenceThatDoesNotRise(playerSlot, reader.ReadInt64("sequence"), at);
            reader.ReadBlock("payload", _payloadByteLimit);
        }

        reader.ExpectEnd();
    }

    // The commands of this tick's turn into the world's queue, in the order the turn lists them. Every record
    // was judged by RefuseATurnNoPeerSent, which ran over these same bytes.
    private void SubmitTheTurn(long tick, int turnBytes)
    {
        var reader = ReaderOfTheTurn(tick, turnBytes, out var count);
        for (var i = 0; i < count; i++)
        {
            var at = turnBytes - reader.Remaining;
            var type = TypeOf(reader.ReadUInt64("command type"), at);
            var playerSlot = SlotIn(reader.ReadInt32("player slot"), at);
            var sequence = reader.ReadInt64("sequence");
            var payload = reader.ReadBlock("payload", _payloadByteLimit);
            _world.Submit(new Command(type, playerSlot, tick, sequence, payload));
        }
    }

    private ByteReader ReaderOfTheTurn(long tick, int turnBytes, out int count)
    {
        var reader = new ByteReader(_turn.AsSpan(0, turnBytes));
        reader.ReadByte("message kind");
        var turnTick = reader.ReadInt64("turn tick");
        if (turnTick != tick)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The turn that reached peer {_transport.LocalPeer} is for tick {turnTick}, and the tick "
                    + $"it waits to run is {tick}."),
                sizeof(byte),
                "turn tick");
        }

        count = reader.ReadCount("turn commands", _gatheredCommandCapacity, PeerMessage.SmallestRecordBytes);
        return reader;
    }

    // A slot's commands reach the peer that gathers in the order that slot sent them, because a transport
    // keeps a sender's order and a slot's sequence numbers rise, so a turn lists one slot's commands with
    // rising sequences. A record that stands still or goes back is a message no peer sent - and is the one a
    // world's queue would refuse with an ArgumentException rather than as the bad message it is.
    private void RefuseASequenceThatDoesNotRise(int playerSlot, long sequence, int at)
    {
        var last = _lastSequenceInTurn[playerSlot];
        if (last >= sequence)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The turn that reached peer {_transport.LocalPeer} lists a command of player slot "
                    + $"{playerSlot} with sequence {sequence} after one with sequence {last}, and a slot's "
                    + $"commands come in the order it sent them."),
                at,
                "sequence");
        }

        _lastSequenceInTurn[playerSlot] = sequence;
    }

    private NamespacedId TypeOf(ulong key, int at)
    {
        var found = Array.BinarySearch(_typeKeys, key);
        if (found < 0)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"No command type of this session has the key {key}."),
                at,
                "command type");
        }

        return _types[found];
    }

    private int SlotIn(int playerSlot, int at)
    {
        if ((uint)playerSlot >= (uint)SlotCount)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Player slot {playerSlot} is not one of the {SlotCount} slots this session holds."),
                at,
                "player slot");
        }

        return playerSlot;
    }
}
