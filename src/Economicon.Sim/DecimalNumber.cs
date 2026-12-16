// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// What counts as a decimal number in a world's state: the two IEEE 754 types, whose results hold on the one
/// machine that computed them and not on every machine (design section 5). A tier L assembly may not name
/// them (ECON0100), so they are matched through their type code; an enum is not one of them, since
/// <see cref="Type.GetTypeCode"/> gives an enum the code of the whole number it is built on.
/// </summary>
internal static class DecimalNumber
{
    /// <summary>
    /// The two types as a refusal names them: written out, because this assembly may not name them and a
    /// tier L assembly may hold no table of types either (ECON0102). These are the names
    /// <see cref="Type.ToString"/> gives, so a refusal reads the same for a decimal column as for any other.
    /// </summary>
    internal const string Names = "System.Double or System.Single";

    /// <summary>Whether a value of <paramref name="type"/> is a decimal number.</summary>
    internal static bool Is(Type type) =>
        !type.IsEnum && Type.GetTypeCode(type) is TypeCode.Double or TypeCode.Single;
}
