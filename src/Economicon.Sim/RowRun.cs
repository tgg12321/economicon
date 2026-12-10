// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim;

/// <summary>
/// A run of a table's rows that one batch of removals and spawns moves as a block: <see cref="Length"/> rows
/// from row <see cref="From"/>, each <see cref="Shift"/> rows further on (back, when negative).
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly struct RowRun(int from, int length, int shift)
{
    internal int From { get; } = from;

    internal int Length { get; } = length;

    internal int Shift { get; } = shift;
}
