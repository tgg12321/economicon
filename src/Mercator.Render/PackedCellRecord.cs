// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Mercator.Render;

/// <summary>
/// A <see cref="CellRecord"/> as the lit vertex shader's storage buffer holds it: the colour's four bytes in
/// one word, then the height and the glow. Three four-byte fields, which std430 - the layout a GPU storage
/// buffer must respect - packs with no padding at all, so a set of these is 12 bytes a cell and goes to the
/// GPU as it stands (progress.md, T5).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct PackedCellRecord(uint Colour, float Height, float Glow)
{
    internal static PackedCellRecord Of(in CellRecord record) => new(
        record.Colour.Red
            | ((uint)record.Colour.Green << 8)
            | ((uint)record.Colour.Blue << 16)
            | ((uint)record.Colour.Alpha << 24),
        record.Height,
        record.Glow);
}
