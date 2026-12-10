// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim;

/// <summary>Where a live entity's values are: the number of its archetype's table and its row there.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly struct EntityLocation(int table, int row)
{
    internal int Table { get; } = table;

    internal int Row { get; } = row;
}
