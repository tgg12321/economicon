// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;

namespace Economicon.Core.Tests;

/// <summary>
/// What <see cref="DMath"/>'s approximated functions are checked against: the square root, exponential,
/// logarithm and power of a <see cref="Fixed64"/>, each as a <see cref="BigInteger"/> count of 2⁻¹²⁸ steps,
/// 96 bits past Fixed64's own last place of 2⁻³². A <c>double</c> carries 53 significant bits and cannot
/// decide a Fixed64's last bit at all, which is why this exists (work/m1-fixed-math/progress.md, T10).
/// </summary>
internal static partial class AccuracyReference
{
    /// <summary>The fraction bits a reference value carries, 96 past the 32 a <see cref="Fixed64"/> has.</summary>
    public const int FractionBits = 128;

    /// <summary>
    /// How far a reference value can sit from the true result, in its own steps of 2⁻¹²⁸. Every function
    /// here is summed at 256 fraction bits and rounded to 128, which leaves the series and its roundings far
    /// below one step and the final rounding at half a step (work/m1-fixed-math/progress.md, T10).
    /// </summary>
    public const int Uncertainty = 2;

    // Q32.32's own scale, which a Fixed64's raw value counts in.
    private const int Fixed64FractionBits = 32;

    /// <summary>
    /// The square root, which is exact: the integer square root of the value shifted up by twice the
    /// reference's fraction bits is the root to the step below, with nothing approximated on the way.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is negative.</exception>
    public static BigInteger Sqrt(Fixed64 value)
    {
        if (value.Raw < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                "The reference Sqrt is defined for zero and above; a negative value has no real root.");
        }

        // √(raw·2⁻³²)·2¹²⁸ = √(raw·2²·¹²⁸⁻³²), so one integer square root gives the whole result.
        return IntegerSquareRoot((BigInteger)value.Raw << ((2 * FractionBits) - Fixed64FractionBits));
    }
}
