// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>What kind of number the cells of a rasterized field held.</summary>
public enum FieldElementType
{
    /// <summary>
    /// Whole numbers: counts, money, anything held as a <see cref="long"/>. Named for the numbers and not for
    /// the C# type, which the naming rules do not allow in an identifier.
    /// </summary>
    Whole,

    /// <summary>
    /// <see cref="Fixed64"/> values, drawn by their raw counts of 2⁻³² steps exactly as whole numbers are, so
    /// the minimum and the maximum of the description are raw counts too.
    /// </summary>
    Fixed64,

    /// <summary>
    /// Decimal numbers of 64 bits, mixed over the range of the grid's finite cells, with the cells that are
    /// no number and the cells that are endless in <see cref="FieldRamp.OffScale"/> and counted apart. Named
    /// for the IEEE 754 form and not for the C# type, which a simulation assembly may not name at all.
    /// </summary>
    Binary64,

    /// <summary>The same, of 32 bits.</summary>
    Binary32,
}
