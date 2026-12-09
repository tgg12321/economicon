// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim;

/// <summary>
/// An entity that is still to be spawned: the row of its table's staging columns that holds the values it
/// will start with. Good until the world's next structural changes are applied.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly struct StagedSpawn(int table, int row)
{
    internal int Table { get; } = table;

    internal int Row { get; } = row;
}
