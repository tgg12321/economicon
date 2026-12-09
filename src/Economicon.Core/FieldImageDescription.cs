// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Core;

/// <summary>
/// How a field image was drawn: its size, what kind of numbers its cells held, the range of values the ramp
/// was stretched over, and the ramp that coloured them. A picture is never read without its scale, so
/// whatever shows a field image shows this beside it. <see cref="FieldImageJson.Write"/> writes it as JSON
/// and documents every field of that JSON.
/// </summary>
/// <param name="Width">The image's width in pixels, one for each cell of a grid row.</param>
/// <param name="Height">The image's height in pixels, one for each grid row.</param>
/// <param name="ElementType">What kind of number the cells held.</param>
/// <param name="Minimum">
/// The lowest value in the grid, which took the first of <paramref name="Stops"/>; for a
/// <see cref="Fixed64"/> field, its raw count of 2⁻³² steps.
/// </param>
/// <param name="Maximum">The highest value in the grid, which took the last of <paramref name="Stops"/>.</param>
/// <param name="Mapping">The name of the colour ramp the image was drawn with, <see cref="FieldRamp.Name"/>.</param>
/// <param name="Stops">
/// The ramp's colour stops in order, from the minimum's colour to the maximum's
/// (<see cref="FieldRamp.Stops"/>).
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct FieldImageDescription(
    int Width,
    int Height,
    FieldElementType ElementType,
    long Minimum,
    long Maximum,
    string Mapping,
    ReadOnlyMemory<FieldColour> Stops);
