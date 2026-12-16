// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Net;
using Economicon.Persistence;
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
public sealed partial class PlaySession
{
    // Below every sequence number a command can carry, so the first record of a slot in a turn rises above it.
    private const long NoCommandYet = -1;

    private readonly World _world;
    private readonly ITransport _transport;
    private readonly int _orderingPeer;
    private readonly int _payloadByteLimit;
    private readonly int _gatheredCommandCapacity;
    private readonly long[] _nextSequence;

    // The sequence of the last record each slot had in the turn being read, reset for every turn: what a
    // record of that slot has to rise above (see RefuseASequenceThatDoesNotRise).
    private readonly long[] _lastSequenceInTurn;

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

    // Where every command of every turn is written, or null for a session that records none.
    private readonly CommandLogWriter? _commandLog;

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
        _lastSequenceInTurn = new long[setup.SlotCount];
        (_typeKeys, _types) = SortedByKey(setup.CommandTypes);
        // Room from the start for the largest command this session can write, rather than growing into it:
        // a buffer a writer grows is a tick that allocates, and the tick it would grow on is the first tick
        // of every world of every run (.claude/rules/performance.md).
        _command = new ByteWriter(
            transport.MessageByteLimit,
            PeerMessage.CommandHeaderBytes + setup.CommandPayloadByteLimit);
        _received = new byte[transport.MessageByteLimit];
        _turn = new byte[transport.MessageByteLimit];
        _ordering = transport.LocalPeer == setup.OrderingPeer
            ? new OrderingPeer(transport, setup, _typeKeys, _types)
            : null;
        _commandLog = setup.CommandLog;
    }

    /// <summary>How many player slots the session holds.</summary>
    public int SlotCount { get; }

    /// <summary>How many ticks ahead a submitted command targets: k of design section 8.</summary>
    public int TurnDelay { get; }

    /// <summary>
    /// Whether the session records every command of every turn in a command log. A host reads it to see
    /// that a run is being recorded even before a command has been submitted: a run of a world with no
    /// command type records a log of no commands, which is not the same thing as recording nothing.
    /// </summary>
    public bool RecordsCommands => _commandLog is not null;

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
    /// last tick run. The payload is copied into the message, so the caller may reuse its bytes. While the
    /// session waits on a turn it has gathered itself, the tick the delay points at can carry no more
    /// commands, and the command goes to the first tick that can (see <see cref="WaitingOnTurnForTick"/>).
    /// </summary>
    /// <returns>The tick the command was sent for, which is the first tick that can apply it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The session has no such player slot.</exception>
    /// <exception cref="ArgumentException">
    /// The session carries no such command type, or the payload is over the limit it was built with.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The ordering peer holds as many unpolled bytes as it has room for.
    /// </exception>
    public long Submit(int playerSlot, NamespacedId type, ReadOnlySpan<byte> payload)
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
                + $"{(_types.Length == 0 ? "none" : string.Join(", ", _types))}.",
                nameof(type));
        }

        _command.Clear();
        _command.WriteByte(PeerMessage.CommandKind);
        _command.WriteUInt64(type.Key);
        _command.WriteInt32(playerSlot);
        var targetTick = TargetTick();
        _command.WriteInt64(targetTick);
        _command.WriteInt64(_nextSequence[playerSlot]);
        _command.WriteBlock(payload);
        _transport.Send(_orderingPeer, _command.Written);

        // Counted once the message is away, so a refused send leaves no gap in the slot's sequence.
        _nextSequence[playerSlot]++;
        return targetTick;
    }

    /// <summary>
    /// Runs the world's next tick, with the commands of that tick's turn applied through the world's command
    /// queue. False means the turn for that tick has not arrived: nothing ran, nothing waited, and the
    /// caller may do something else and come back.
    /// </summary>
    /// <exception cref="ByteFormatException">A message a peer sent does not read as a command or a turn.</exception>
    /// <exception cref="InvalidOperationException">
    /// A peer sent more commands, or more payload bytes, for ticks to come than this session's ordering peer
    /// holds room for. It is that command that is refused: the session is where it was, so the caller may
    /// come back and the tick runs with the commands the peer did keep.
    /// </exception>
    /// <exception cref="Economicon.Sim.WorldFaultedException">
    /// A tick of the world failed. Refused before anything is taken off the transport or recorded, so the
    /// turn for the broken tick is still waiting and a restored session plays it.
    /// </exception>
    public bool TryAdvance()
    {
        // First, before a turn is taken off the transport or a command is recorded: a turn spent on a tick
        // that never ran is a turn the restored session cannot play, and every peer's world parts from it.
        _world.ThrowIfFaulted(nameof(TryAdvance));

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

        // Taken off the session before it is read: a turn the session refuses is a message that has been
        // delivered and judged, so the next poll reads the next turn rather than those bytes again.
        var turnBytes = _turnByteCount;
        _turnByteCount = 0;
        RefuseATurnNoPeerSent(tick, turnBytes);
        SubmitTheTurn(tick, turnBytes);
        RecordTheCommandsOf(tick);
        WaitingOnTurnForTick = -1;
        _world.Advance();
        return true;
    }

    // The tick's commands into the command log, read back off the world's own queue so that they are
    // recorded in the order that tick applies them - target tick, then player slot, then sequence - and not
    // in the order the turn happened to list them. The commands the tick rejects are among them: the queue
    // holds every command submitted, and rejection is a no-op inside the tick (design section 4.7). A tick
    // with no commands writes nothing.
    private void RecordTheCommandsOf(long tick)
    {
        if (_commandLog is null)
        {
            return;
        }

        var queued = _world.QueuedCommandCount;
        for (var i = 0; i < queued; i++)
        {
            var command = _world.GetQueuedCommand(i);
            if (command.TargetTick == tick)
            {
                _commandLog.Record(command);
            }
        }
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
        if (setup.CommandLog is { } log && log.CommandPayloadByteLimit < setup.CommandPayloadByteLimit)
        {
            throw new ArgumentOutOfRangeException(
                nameof(setup),
                log.CommandPayloadByteLimit,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The command log takes a command of {log.CommandPayloadByteLimit} payload bytes, and "
                    + $"this session carries commands of up to {setup.CommandPayloadByteLimit}: a command "
                    + $"over the log's limit would be refused in the middle of a run."));
        }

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

        RefuseWhatOneMessageCannotCarry(setup, transport);
    }

    // A command is one message and a tick's turn is one message, so both of the sizes the capacities imply
    // have to fit the transport's limit. Judged when the session is built, because neither can be made to
    // fit once a tick has the commands in hand.
    private static void RefuseWhatOneMessageCannotCarry(PlaySessionBuilder setup, ITransport transport)
    {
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

        // Every command of the pile may target one tick: capacities a turn cannot be written from are
        // refused here rather than when a tick fills the pile, where the session would have gathered a turn
        // it could not send (adversary round 1, finding 1).
        var largestTurnBytes = PeerMessage.LargestTurnBytesOfAPileOf(
            setup.GatheredCommandCapacity, setup.GatheredPayloadByteCapacity);
        if (largestTurnBytes > transport.MessageByteLimit)
        {
            throw new ArgumentOutOfRangeException(
                nameof(setup),
                largestTurnBytes,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The ordering peer of this session holds {setup.GatheredCommandCapacity} commands and "
                    + $"{setup.GatheredPayloadByteCapacity} payload bytes for ticks to come, and every one "
                    + $"of them may target one tick: that tick's turn would be {largestTurnBytes} bytes, "
                    + $"over the {transport.MessageByteLimit} bytes a message of this transport may carry. "
                    + $"A transport that carries {largestTurnBytes} bytes a message, or a smaller pile, is "
                    + $"a session that can always send the turn it gathered."));
        }
    }

    // None is a session of a world whose modules register no command type - the engine's benchmark worlds
    // are such worlds, and every world of a run is played inside a session - and it carries no command:
    // Submit refuses every type, and so does a command message off the transport.
    private static (ulong[] Keys, NamespacedId[] Types) SortedByKey(IReadOnlyList<NamespacedId> types)
    {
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
}
