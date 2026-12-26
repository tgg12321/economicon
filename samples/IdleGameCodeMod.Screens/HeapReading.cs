// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace IdleGameCodeMod.Screens;

/// <summary>
/// The heap as the mod's screen shows it: one row, one field a column, in the order the columns are shown.
/// Both are whole numbers of the same width, so the struct has no gap between them for a comparison of two
/// rows to read as a change.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct HeapReading
{
    /// <summary>How much scrap is on the heap right now.</summary>
    public long OnTheHeap;

    /// <summary>How much scrap the run has taken off it.</summary>
    public long TakenOut;
}
