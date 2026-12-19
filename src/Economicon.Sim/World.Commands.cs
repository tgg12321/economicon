// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a world's commands reach it through: the one way anything outside a world changes it (design
/// section 4.7). The queue itself is <see cref="CommandQueue"/>; these are the calls a host, a console, a
/// peer or a test submits and reads back by.
/// </summary>
public sealed partial class World
{
    /// <summary>
    /// How many command types the world's modules registered, the engine's own
    /// <see cref="Tunables.CommandType"/> among them: what a host hands a session, and what goes into a
    /// command log's header, so a command naming its type by key alone reads back as <c>pack:name</c>.
    /// </summary>
    public int CommandTypeCount => _registeredCommands.Types.Count;

    /// <summary>
    /// The <paramref name="order"/>th command type the world's modules registered, in registration order,
    /// which is the modules' dependency order and so the same list in every process.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="order"/> is negative or is not under <see cref="CommandTypeCount"/>.
    /// </exception>
    public NamespacedId GetCommandType(int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order, _registeredCommands.Types.Count);
        return _registeredCommands.Types[order].Id;
    }

    /// <summary>
    /// Whether <paramref name="payload"/> reads as the input of the command type <paramref name="type"/>:
    /// the question the tick that applies a command asks of its bytes
    /// (<see cref="CommandRejections.UnreadablePayload"/>), asked before anything is submitted. A host that
    /// writes commands of its own - a scenario file's scripted ones, a tool's - refuses bytes that are not
    /// an input rather than watching a run reject every command of them.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// No module of this world registered a command type under <paramref name="type"/>, so there is no
    /// input to read the bytes as (<see cref="CommandTypeCount"/> lists the ones there are).
    /// </exception>
    public bool CommandPayloadReads(NamespacedId type, ReadOnlySpan<byte> payload) =>
        RegisteredCommandType(type) is { } registered
            ? registered.PayloadReads(payload)
            : throw new ArgumentException(
                $"No module of this world registered a command type '{type}'.", nameof(type));

    // The command type a world's modules registered under an ID, or none when no module did. Walked rather
    // than looked up: this is asked once per command of a load or a host's own bytes, never in a tick, which
    // searches the sorted list the command step built.
    internal CommandType? RegisteredCommandType(NamespacedId type)
    {
        foreach (var registered in _registeredCommands.Types)
        {
            if (registered.Id == type)
            {
                return registered;
            }
        }

        return null;
    }

    /// <summary>
    /// How many commands the last tick that ran refused: a tick that refused none, and a world that has not
    /// advanced, have none. Every refusal is also a sim event of the engine's own type for the world's own
    /// packs (<see cref="CommandRejections.EventType"/>). The refusals a faulted world lists are the failed
    /// tick's own, because that tick applied its commands before a later system of it threw
    /// (<see cref="Fault"/>).
    /// </summary>
    public int RejectedCommandCount => _rejectedCommands.Count;

    /// <summary>
    /// The <paramref name="index"/>th command the last tick that ran refused, in the order it refused them,
    /// which is the order it applied them: what it was and why, with its type and reason named
    /// (<see cref="RejectedCommand"/>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is negative or is not under <see cref="RejectedCommandCount"/>.
    /// </exception>
    public RejectedCommand GetRejectedCommand(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _rejectedCommands.Count);
        return _rejectedCommands[index];
    }

    /// <summary>
    /// How many commands are queued for ticks the world has not run yet, which on a faulted world are the
    /// ticks the failed one never reached: a faulted world still holds them (<see cref="Fault"/>).
    /// </summary>
    public int QueuedCommandCount => _commandQueue.Count;

    /// <summary>
    /// The queued command that applies <paramref name="index"/>th: by target tick, then player slot, then
    /// sequence, whatever order the commands were submitted in. Its payload is over the queue's own bytes,
    /// good until the next <see cref="Submit"/> or <see cref="Advance"/>. A new world built from the same
    /// inputs and handed every queued command goes on as this one does.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is negative or is not under <see cref="QueuedCommandCount"/>.
    /// </exception>
    public Command GetQueuedCommand(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _commandQueue.Count);
        return _commandQueue[index];
    }

    /// <summary>
    /// Queues a command for the tick it targets: the one way anything outside the world changes it (design
    /// section 4.7). The host calls it between two ticks; a command for <see cref="Tick"/> applies on the next
    /// <see cref="Advance"/>. The world copies the payload. Nothing is checked against the world's state
    /// here: the command's own action validates it in the tick that applies it, so every machine decides the
    /// same way whenever the command arrived.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The command targets a tick that has already run, another command with its target tick, player slot
    /// and sequence is queued, or its payload is over <see cref="WorldBuilder.CommandPayloadByteLimit"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The queue holds <see cref="WorldBuilder.CommandCapacity"/> commands or has no room left in its
    /// <see cref="WorldBuilder.CommandPayloadByteCapacity"/> bytes, or a tick is running: a system changes
    /// the world by calling an action, never by submitting a command.
    /// </exception>
    /// <exception cref="WorldFaultedException">
    /// A tick of the world failed: the restore that is the only way on replaces the queue, so a command
    /// taken now would be dropped without a word (<see cref="Fault"/>).
    /// </exception>
    public void Submit(in Command command)
    {
        ThrowIfFaulted(nameof(Submit));
        if (_running != NoSystem)
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"System '{_schedule.IdAt(_running)}' submitted a command of type '{command.Type}' while tick "
                + $"{Tick} runs: commands come from the host between two ticks, and a system calls an action "
                + $"directly."));
        }

        if (command.TargetTick < Tick)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The command of type '{command.Type}' from player slot {command.PlayerSlot} with sequence "
                    + $"{command.Sequence} targets tick {command.TargetTick}, which has already run: the "
                    + $"world's next tick is {Tick}."),
                nameof(command));
        }

        _commandQueue.Submit(in command);
    }

    /// <summary>
    /// Queues a command whose payload is <paramref name="input"/>, written through the byte format: the call
    /// a host, a console or a mod makes when it has the action's input in hand rather than bytes off a wire.
    /// <paramref name="write"/> is the <c>Write</c> the build generated into the input's struct
    /// (<see cref="ByteFormatAttribute"/>), so the bytes that reach the queue are the ones the command type's
    /// reader reads back. Everything else is <see cref="Submit(in Command)"/>.
    /// </summary>
    /// <param name="type">The command type a module registered, <c>pack:name</c>.</param>
    /// <param name="playerSlot">The slot of the player the command comes from.</param>
    /// <param name="targetTick">The tick that applies the command.</param>
    /// <param name="sequence">The command's number among those of its player slot.</param>
    /// <param name="input">What the command tells its action.</param>
    /// <param name="write">The input's generated <c>Write</c>.</param>
    /// <exception cref="ArgumentException">
    /// The command targets a tick that has already run, or another command with its target tick, player slot
    /// and sequence is queued.
    /// </exception>
    /// <exception cref="ArgumentNullException"><paramref name="write"/> is null.</exception>
    /// <exception cref="ByteFormatException">
    /// The input takes more than <see cref="WorldBuilder.CommandPayloadByteLimit"/> bytes, the most a command
    /// of this world may carry.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The queue holds <see cref="WorldBuilder.CommandCapacity"/> commands or has no room left in its
    /// <see cref="WorldBuilder.CommandPayloadByteCapacity"/> bytes, or a tick is running.
    /// </exception>
    /// <exception cref="WorldFaultedException">A tick of the world failed, as <see cref="Submit(in Command)"/>.</exception>
    public void Submit<TInput>(
        NamespacedId type,
        int playerSlot,
        long targetTick,
        long sequence,
        in TInput input,
        CommandPayloadWriter<TInput> write)
        where TInput : unmanaged
    {
        ArgumentNullException.ThrowIfNull(write);

        // Before the payload is written: what a host is told about a faulted world is the fault, never the
        // byte format's refusal of an input the world would not have queued anyway.
        ThrowIfFaulted(nameof(Submit));
        _payload.Clear();
        write(_payload, in input);
        Submit(new Command(type, playerSlot, targetTick, sequence, _payload.Written));
    }
}
