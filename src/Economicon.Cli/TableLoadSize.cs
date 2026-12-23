// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Cli;

/// <summary>
/// How big a run of the table load is: the rows its source holds and the area in logical units the table is
/// shown in. <see cref="Full"/> is the shape goal.md's budget names; a test runs the same load at a size
/// small enough to finish in the fast tier.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct TableLoadSize(int Rows, int AreaWidth, int AreaHeight)
{
    /// <summary>The shape goal.md asks for (goal.md, <c>Performance</c>).</summary>
    internal static TableLoadSize Full => new(10_000, 2_560, 1_440);

    /// <summary>The rows the area shows whole, which is what a frame may lay out, give or take its edges.</summary>
    internal int VisibleRows => AreaHeight / TableLoad.RowHeight;
}
