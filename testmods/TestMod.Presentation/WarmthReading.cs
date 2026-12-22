// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace TestMod.Presentation;

/// <summary>
/// One cell of the mod's floor as a table shows it: which cell of the floor it is, and how warm that cell
/// has grown. One field a column, in the order the columns are shown, and two whole numbers of the same
/// width, so the struct has no gap between them for a comparison to read as a change.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct WarmthReading
{
    /// <summary>The cell's place in the floor, counted across the rows from the top left corner.</summary>
    public long Cell;

    /// <summary>The warmth the simulation published for that cell.</summary>
    public long Warmth;
}
