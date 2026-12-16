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
/// <see cref="Fixed64"/> field, its raw count of 2⁻³² steps. Zero for a decimal field, whose range is in
/// <see cref="MinimumText"/> and <see cref="MaximumText"/> instead.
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
    ReadOnlyMemory<FieldColour> Stops)
{
    /// <summary>
    /// The store whose column the grid was, <c>pack:name</c>, for a picture drawn from a world's state. The
    /// default ID, whose text is empty, for a picture of a plain grid of values, which came from no store:
    /// then <see cref="Column"/> means nothing either, and neither is in the JSON.
    /// </summary>
    public NamespacedId Store { get; init; }

    /// <summary>
    /// Which column of <see cref="Store"/> the grid was, numbered from 0. It means something only where
    /// <see cref="Store"/> names a store.
    /// </summary>
    public int Column { get; init; }

    /// <summary>
    /// <see cref="Minimum"/> written out as a decimal number, which whoever drew the grid supplies: a
    /// simulation assembly can hold the bits of a decimal number but can neither do arithmetic on one nor
    /// write one out, so the range of a decimal field travels as text. None for a field of whole numbers or
    /// <see cref="Fixed64"/> values, whose range the raw ends already say, and none for a decimal field with
    /// no finite cell.
    /// </summary>
    public string? MinimumText { get; init; }

    /// <summary><see cref="Maximum"/> written out the same way.</summary>
    public string? MaximumText { get; init; }

    /// <summary>
    /// How many cells of a decimal field were no number at all, drawn in <see cref="FieldRamp.OffScale"/>
    /// and left out of the range.
    /// </summary>
    public int NotANumberCells { get; init; }

    /// <summary>How many cells were endless, drawn and left out the same way.</summary>
    public int InfiniteCells { get; init; }
}
