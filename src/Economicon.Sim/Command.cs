// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// An action arriving from outside the world: a player, the console, a script, a network peer, a test (design
/// section 4.7). The host hands it to <see cref="World.Submit"/> between two ticks, and the tick it targets
/// applies it. Its payload is bytes, the form sessions, command logs and saves carry commands in, and the
/// command only borrows them: the world copies them when it queues the command.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly ref struct Command
{
    /// <summary>A command as its sender made it.</summary>
    /// <param name="type">The command type a module registered, <c>pack:name</c>.</param>
    /// <param name="playerSlot">The slot of the player the command comes from.</param>
    /// <param name="targetTick">The tick that applies the command.</param>
    /// <param name="sequence">The command's number among those of its player slot.</param>
    /// <param name="payload">What the command type reads its action's input from.</param>
    public Command(NamespacedId type, int playerSlot, long targetTick, long sequence, ReadOnlySpan<byte> payload)
    {
        Type = type;
        PlayerSlot = playerSlot;
        TargetTick = targetTick;
        Sequence = sequence;
        Payload = payload;
    }

    /// <summary>The command type, by the ID a module registered it under.</summary>
    public NamespacedId Type { get; }

    /// <summary>The slot of the player the command comes from: the first thing a tick orders its commands by.</summary>
    public int PlayerSlot { get; }

    /// <summary>The number of the tick that applies the command.</summary>
    public long TargetTick { get; }

    /// <summary>
    /// The command's number among those of its player slot: what a tick orders one slot's commands by. A tick
    /// takes one command for each player slot and sequence.
    /// </summary>
    public long Sequence { get; }

    /// <summary>The bytes the command type reads its action's input from.</summary>
    public ReadOnlySpan<byte> Payload { get; }
}
