// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// All commands outside the world snapshot, including the received turn. The turn uses type keys and
/// implicit target ticks, so it is decoded here into the commands the world's remapper already walks.
/// Payload replacements reach the saved turn only after that walk has found no missing content.
/// </summary>
internal sealed class SavedSessionCommands(SaveSession session, World world) : ISavedCommandsToCome
{
    private List<SnapshotCommand>? _turnCommands;

    public int CommandCount => session.CommandCount + TurnCommands.Count;

    public Command GetCommand(int at)
    {
        if (at < session.CommandCount)
        {
            return session.GetCommand(at);
        }

        var command = TurnCommands[at - session.CommandCount];
        return new Command(
            command.Type, command.PlayerSlot, command.TargetTick, command.Sequence,
            session.Turn.Slice(command.PayloadOffset, command.PayloadLength));
    }

    public void ReplacePayload(int at, ReadOnlySpan<byte> payload)
    {
        if (at < session.CommandCount)
        {
            session.ReplacePayload(at, payload);
            return;
        }

        var command = TurnCommands[at - session.CommandCount];
        session.ReplaceTurnPayload(command.PayloadOffset, payload);
    }

    // Lazy: a load with unchanged content numbering needs no command decoding at all.
    private List<SnapshotCommand> TurnCommands => _turnCommands ??= ReadTurn();

    private List<SnapshotCommand> ReadTurn()
    {
        List<SnapshotCommand> commands = [];
        if (session.Turn.IsEmpty)
        {
            return commands;
        }

        var reader = new ByteReader(session.Turn);
        if (reader.ReadByte("turn kind") != 2)
        {
            throw new ByteFormatException("A saved turn must carry the turn message kind 2.", 0, "turn kind");
        }

        var tick = reader.ReadInt64("turn tick");
        const int smallestRecord = sizeof(ulong) + sizeof(int) + sizeof(long) + sizeof(uint);
        var count = reader.ReadCount("turn commands", reader.Remaining / smallestRecord, smallestRecord);
        for (var at = 0; at < count; at++)
        {
            var key = reader.ReadUInt64("command type");
            var slot = reader.ReadInt32("player slot");
            var sequence = reader.ReadInt64("sequence");
            var payload = reader.ReadBlock("payload", session.Turn.Length);
            commands.Add(new SnapshotCommand
            {
                Type = TypeOf(key),
                PlayerSlot = slot,
                TargetTick = tick,
                Sequence = sequence,
                PayloadOffset = session.Turn.Length - reader.Remaining - payload.Length,
                PayloadLength = payload.Length,
            });
        }

        reader.ExpectEnd();
        return commands;
    }

    // An unknown type is left unchanged, just as it is in the saved world's command queue. The session
    // rejects it when played; this world has no registration that could locate references in its bytes.
    private NamespacedId TypeOf(ulong key)
    {
        for (var at = 0; at < world.CommandTypeCount; at++)
        {
            var type = world.GetCommandType(at);
            if (type.Key == key)
            {
                return type;
            }
        }

        return default;
    }
}
