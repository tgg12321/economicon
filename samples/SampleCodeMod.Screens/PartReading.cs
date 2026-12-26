// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace SampleCodeMod.Screens;

/// <summary>
/// One part of the mod's tally as its screen shows it: one row, one field a column, in the order the columns
/// are shown. Both are whole numbers of the same width, so the struct has no gap between them for a
/// comparison of two rows to read as a change.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct PartReading
{
    /// <summary>What the mod has tallied for this part so far.</summary>
    public long Tallied;

    /// <summary>What one tick adds to it, as this part's own def wrote it.</summary>
    public long Step;
}
