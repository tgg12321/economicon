// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim;

/// <summary>
/// Where one archetype table's rows are in the bytes of a component being read back: how many rows, the byte
/// its entity IDs start at, and the byte its values start at, both counted from the component's own start
/// (work/m2-snapshots/progress.md, T3).
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly struct RestoredRows(int count, int idsAt, int valuesAt)
{
    internal int Count { get; } = count;

    internal int IdsAt { get; } = idsAt;

    internal int ValuesAt { get; } = valuesAt;
}
