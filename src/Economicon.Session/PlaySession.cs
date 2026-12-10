// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Net;
using Economicon.Sim;

namespace Economicon.Session;

/// <summary>
/// One world played the way a multiplayer game plays it, whether one player or many are in it (principle 6).
/// A command submitted here is given its player slot, the next sequence number of that slot and the tick the
/// turn delay points at, crosses the transport as bytes to the ordering peer, comes back inside that tick's
/// turn, and reaches the world through its command queue. No tick runs before its turn has arrived
/// (design section 8), so a single-player run takes the path peers take and nothing in it goes untested.
/// </summary>
/// <remarks>
/// Built by <see cref="PlaySessionBuilder"/>. Everything a peer sends is untrusted input: a command or a turn
/// is read with <see cref="ByteReader"/> under the payload limit the host passed in, and a message that does
/// not read is a <see cref="ByteFormatException"/>. The order a tick's commands apply in is the world's
/// command queue's doing - (player slot, sequence) - and the session never reorders them.
/// </remarks>
public sealed class PlaySession
{
    private readonly World _world;
    private readonly ITransport _transport;
    private readonly int _orderingPeer;
    private readonly int _payloadByteLimit;
    private readonly int _gatheredCommandCapacity;
    private readonly long[] _nextSequence;

    // The command types this session carries, by key, sorted so a key off the transport resolves by a binary
    // search with nothing allocated. The key is the same number in every process (NamespacedId), so a peer,
    // a log read back and a machine of another kind all resolve a type the same way, whatever order the
    // modules registered in.
    private readonly ulong[] _typeKeys;
    private readonly NamespacedId[] _types;

    private readonly ByteWriter _command;
    private readonly byte[] _received;

    // The turn this peer has been sent and not yet run, kept whole: the receive loop stops at a turn, so
    // whatever was sent behind it stays in the inbox and keeps its sender's order.
    private readonly byte[] _turn;

    // Only the session whose own peer gathers the turns has one.
    private readonly OrderingPeer? _ordering;

    private int _turnByteCount;

    internal PlaySession(World world, ITransport transport, PlaySessionBuilder setup)
    {
        RefuseASessionNoPlayCanHave(setup, transport);
        RefuseCapacitiesNoSessionCanHave(setup, transport);
        _world = world;
        _transport = transport;
        _orderingPeer = setup.OrderingPeer;
        _payloadByteLimit = setup.CommandPayloadByteLimit;
        _gatheredCommandCapacity = setup.GatheredCommandCapacity;
        SlotCount = setup.SlotCount;
        TurnDelay = setup.TurnDelay;
        _nextSequence = new long[setup.SlotCount];
        (_typeKeys, _types) = SortedByKey(setup.CommandTypes);
        _command = new ByteWriter(transport.MessageByteLimit);
        _received = new byte[transport.MessageByteLimit];
        _turn = new byte[transport.MessageByteLimit];
        _ordering = transport.LocalPeer == setup.OrderingPeer
            ? new OrderingPeer(transport, setup, _typeKeys)
            : null;
    }

    /// <summary>How many player slots the session holds.</summary>
    public int SlotCount { get; }

    /// <summary>How many ticks ahead a submitted command targets: k of design section 8.</summary>
    public int TurnDelay { get; }

    /// <summary>The tick the world runs next, which is the tick the session needs a turn for.</summary>
    public long Tick => _world.Tick;

    /// <summary>
    /// The last tick this peer gathered a turn for: -1 before it has gathered one, and -1 on a peer that
    /// does not gather.
    /// </summary>
    public long LastGatheredTurnTick => _ordering?.LastGatheredTurnTick ?? -1;

    /// <summary>
    /// The tick whose turn the session polled for and did not find, or -1 when it waits on nothing: what a
    /// host shows or logs while a peer's turn is late. A tick that runs clears it, and a session that has not
    /// polled yet waits on nothing.
    /// </summary>
    public long WaitingOnTurnForTick { get; private set; } = -1;

    /// <summary>The sequence number the next command of <paramref name="playerSlot"/> will carry.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The session has no such slot.</exception>
    public long NextSequenceFor(int playerSlot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(playerSlot);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(playerSlot, SlotCount);
        return _nextSequence[playerSlot];
    }

    /// <summary>
    /// Sends a command of <paramref name="type"/> from <paramref name="playerSlot"/> to the ordering peer,
    /// with that slot's next sequence number and the tick the turn delay points at: T + k, where T is the
    /// last tick run. The payload is copied into the message, so the caller may reuse its bytes.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The session has no such player slot.</exception>
    /// <exception cref="ArgumentException">
    /// The session carries no such command type, or the payload is over the limit it was built with.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The ordering peer holds as many unpolled bytes as it has room for.
    /// </exception>
    public void Submit(int playerSlot, NamespacedId type, ReadOnlySpan<byte> payload)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(playerSlot);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(playerSlot, SlotCount);
        if (payload.Length > _payloadByteLimit)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The payload of the command of type '{type}' from player slot {playerSlot} is "
                    + $"{payload.Length} bytes, over the {_payloadByteLimit} bytes a command of this session "
                    + $"may carry."),
                nameof(payload));
        }

        if (Array.BinarySearch(_typeKeys, type.Key) < 0)
        {
            throw new ArgumentException(
                $"This session carries no command type '{type}': it carries "
                + $"{string.Join(", ", _types)}.",
                nameof(type));
        }

        _command.Clear();
        _command.WriteByte(PeerMessage.CommandKind);
        _command.WriteUInt64(type.Key);
        _command.WriteInt32(playerSlot);
        _command.WriteInt64(TargetTick());
        _command.WriteInt64(_nextSequence[playerSlot]);
        _command.WriteBlock(payload);
        _transport.Send(_orderingPeer, _command.Written);

        // Counted once the message is away, so a refused send leaves no gap in the slot's sequence.
        _nextSequence[playerSlot]++;
    }

    /// <summary>
    /// Runs the world's next tick, with the commands of that tick's turn applied through the world's command
    /// queue. False means the turn for that tick has not arrived: nothing ran, nothing waited, and the
    /// caller may do something else and come back.
    /// </summary>
    /// <exception cref="ByteFormatException">A message a peer sent does not read as a command or a turn.</exception>
    public bool TryAdvance()
    {
        var tick = _world.Tick;
        ReceiveUpToATurn();
        if (_ordering is { } ordering && ordering.LastGatheredTurnTick < tick)
        {
            ordering.GatherAndSendTheTurnFor(tick);
            ReceiveUpToATurn();
        }

        if (_turnByteCount == 0)
        {
            WaitingOnTurnForTick = tick;
            return false;
        }

        SubmitTheTurn(tick);
        _turnByteCount = 0;
        WaitingOnTurnForTick = -1;
        _world.Advance();
        return true;
    }

    // The turn delay past the last tick run (World.Tick is the tick to run next, so the last run is one
    // before it), and never a tick whose turn has been gathered already: while a session waits on a turn it
    // has gathered, the tick the delay points at can no longer carry a command, and the first tick that can
    // is the one after the turn it waits on. A session that is not waiting gathers a tick's turn in the call
    // that runs it, so the delay alone decides and k means what it says.
    private long TargetTick() =>
        long.Max(_world.Tick - 1 + TurnDelay, (_ordering?.LastGatheredTurnTick ?? _world.Tick - 1) + 1);

    private static void RefuseASessionNoPlayCanHave(PlaySessionBuilder setup, ITransport transport)
    {
        ArgumentNullException.ThrowIfNull(setup.CommandTypes, nameof(setup));
        if (setup.SlotCount < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(setup),
                setup.SlotCount,
                "A session holds at least one player slot.");
        }

        if (setup.TurnDelay < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(setup),
                setup.TurnDelay,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A turn delay of {setup.TurnDelay} ticks would have a command apply in a tick already "
                    + $"run: the least is 1, the next tick."));
        }

        if ((uint)setup.OrderingPeer >= (uint)transport.PeerCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(setup),
                setup.OrderingPeer,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The network this session's transport is a view of holds {transport.PeerCount} peers, "
                    + $"numbered from 0, so none of them gathers the turns."));
        }
    }

    private static void RefuseCapacitiesNoSessionCanHave(PlaySessionBuilder setup, ITransport transport)
    {
        if (setup.GatheredCommandCapacity < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(setup),
                setup.GatheredCommandCapacity,
                "The ordering peer holds at least one command.");
        }

        if (setup.GatheredPayloadByteCapacity < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(setup),
                setup.GatheredPayloadByteCapacity,
                "The ordering peer holds at least one payload byte.");
        }

        if (setup.CommandPayloadByteLimit < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(setup),
                setup.CommandPayloadByteLimit,
                "A command carries at least one payload byte.");
        }

        var leastMessageBytes = PeerMessage.CommandHeaderBytes + setup.CommandPayloadByteLimit;
        if (transport.MessageByteLimit < leastMessageBytes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(setup),
                setup.CommandPayloadByteLimit,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A command of {setup.CommandPayloadByteLimit} payload bytes is a message of "
                    + $"{leastMessageBytes} bytes, over the {transport.MessageByteLimit} bytes a message of "
                    + $"this transport may carry."));
        }
    }

    private static (ulong[] Keys, NamespacedId[] Types) SortedByKey(IReadOnlyList<NamespacedId> types)
    {
        if (types.Count == 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(types), types.Count, "A session carries at least one command type.");
        }

        var keys = new ulong[types.Count];
        var sorted = new NamespacedId[types.Count];
        for (var i = 0; i < types.Count; i++)
        {
            keys[i] = types[i].Key;
            sorted[i] = types[i];
        }

        Array.Sort(keys, sorted);
        for (var i = 1; i < keys.Length; i++)
        {
            if (keys[i] == keys[i - 1])
            {
                throw new ArgumentException(
                    $"The command types '{sorted[i - 1]}' and '{sorted[i]}' have one key, so a command "
                    + $"message could not say which of them it is.",
                    nameof(types));
            }
        }

        return (keys, sorted);
    }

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

    // The commands of this tick's turn into the world's queue, in the order the turn lists them.
    private void SubmitTheTurn(long tick)
    {
        var reader = new ByteReader(_turn.AsSpan(0, _turnByteCount));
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

        var count = reader.ReadCount("turn commands", _gatheredCommandCapacity, PeerMessage.SmallestRecordBytes);
        for (var i = 0; i < count; i++)
        {
            var at = _turnByteCount - reader.Remaining;
            var type = TypeOf(reader.ReadUInt64("command type"), at);
            var playerSlot = SlotIn(reader.ReadInt32("player slot"), at);
            var sequence = reader.ReadInt64("sequence");
            var payload = reader.ReadBlock("payload", _payloadByteLimit);
            _world.Submit(new Command(type, playerSlot, tick, sequence, payload));
        }

        reader.ExpectEnd();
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
