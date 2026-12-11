// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace TestMod.Presentation;

/// <summary>
/// One cell of the mod's floor as a frame holds it. The row type belongs to the reader's side, which is what
/// keeps the floating point out of every simulation assembly: the sim copies whole numbers and this side's
/// writer converts them (work/m4-publication/progress.md, T2). A field in declared order, because a row of
/// these is what a frame hands a renderer.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct FloorCell
{
    /// <summary>How warm the cell has grown, in the numbers a frame draws from.</summary>
    public float Warmth;
}
