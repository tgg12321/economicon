// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Mercator.Render;

/// <summary>
/// What a lit mesh reads for one cell of the surface it draws. A mesh carries a cell number per vertex
/// (<see cref="IRenderer.CreateMesh"/>) and a set of these records is given to the draw
/// (<see cref="CellRecords"/>), so hundreds of thousands of cells change colour, height or glow without the
/// mesh being sent to the GPU again (goal.md, Approach).
/// </summary>
/// <param name="Colour">
/// The cell's own colour, premultiplied like every colour here (<see cref="Rgba"/>) and multiplied into the
/// surface's colour exactly as an instance's tint is, so a white material and a white tint show the cell's
/// colour as it is.
/// </param>
/// <param name="Height">
/// How far the cell's vertices stand out along their own normals, in the mesh's own units and before the
/// instance's transform. Zero leaves the surface where the mesh's vertices put it.
/// </param>
/// <param name="Glow">
/// How much of its own colour the cell shows where the sun does not reach it, 0 through 1: 0 is a surface the
/// scene's light alone shades, 1 a surface at full colour whichever way it faces.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct CellRecord(Rgba Colour, float Height, float Glow)
{
    /// <summary>Throws if a lit mesh cannot be drawn from this record, naming the part at fault.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The height is not a finite number, or the glow is not a fraction from zero to one.
    /// </exception>
    internal void ThrowIfACellCannotBeDrawnFromIt(string name, int cell)
    {
        if (!float.IsFinite(Height))
        {
            throw new ArgumentOutOfRangeException(
                name, Height, $"Cell {cell} stands out along its normal by a finite number of units.");
        }

        if (!(Glow >= 0f && Glow <= 1f))
        {
            throw new ArgumentOutOfRangeException(
                name, Glow, $"Cell {cell} glows by a fraction of its own colour, from zero to one.");
        }
    }
}
