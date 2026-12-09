// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A command as the queue holds it: the command's own fields, and where its payload sits in the queue's
/// bytes. It keeps the command type's ID and not a registered type, so a command of a type no module
/// registered is queued and listed like any other.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal struct QueuedCommand
{
    internal long TargetTick;
    internal long Sequence;
    internal int PlayerSlot;
    internal int PayloadOffset;
    internal int PayloadLength;
    internal NamespacedId Type;

    /// <summary>
    /// Where this command applies against one with the keys given: under 0 before it, over 0 after it, 0 when
    /// the two would take the same place. The order is the target tick, then the player slot, then the
    /// sequence (design section 4.7).
    /// </summary>
    internal readonly int CompareTo(long targetTick, int playerSlot, long sequence)
    {
        if (TargetTick != targetTick)
        {
            return TargetTick < targetTick ? -1 : 1;
        }

        if (PlayerSlot != playerSlot)
        {
            return PlayerSlot < playerSlot ? -1 : 1;
        }

        return Sequence.CompareTo(sequence);
    }
}
