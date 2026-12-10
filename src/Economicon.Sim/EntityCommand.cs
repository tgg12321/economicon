// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One recorded spawn or removal: the entity to remove, or the staged values of the entity to spawn. Which
/// of the two it is is in the command's sort key (<see cref="EntityCommands"/>), so the other half is unset.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly struct EntityCommand
{
    internal EntityCommand(EntityId removed) => Removed = removed;

    internal EntityCommand(StagedSpawn spawned) => Spawned = spawned;

    internal EntityId Removed { get; }

    internal StagedSpawn Spawned { get; }
}
