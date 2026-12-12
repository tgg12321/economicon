// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// The commands the tick that is running has refused, for the host to read once it closes
/// (<see cref="World.GetRejectedCommand"/>). It takes its room once, at the command queue's capacity, which
/// is the most refusals one tick can have: a tick refusing every command it has still records them without
/// allocating, and a run of a million refused commands holds no more than a tick's worth.
/// </summary>
internal sealed class RejectedCommands(int commandCapacity)
{
    private readonly RejectedCommand[] _refused = new RejectedCommand[commandCapacity];

    internal int Count { get; private set; }

    internal RejectedCommand this[int index] => _refused[index];

    /// <summary>Notes one refusal of the tick that is running.</summary>
    internal void Add(in RejectedCommand refused) => _refused[Count++] = refused;

    /// <summary>
    /// Forgets the last tick's refusals, which the world does as a tick starts: what a host reads is of the
    /// tick that ran last and of no other.
    /// </summary>
    internal void ForgetTheLastTicks() => Count = 0;
}
