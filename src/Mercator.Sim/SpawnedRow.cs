// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Mercator.Core;

namespace Mercator.Sim;

/// <summary>A staged spawn once the allocator has handed out its ID.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly struct SpawnedRow(EntityId id, int stagedRow)
{
    internal EntityId Id { get; } = id;

    internal int StagedRow { get; } = stagedRow;
}
