// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;

namespace Economicon.Core.Tests;

// How a Fixed64 result is measured against a reference value: in units of Fixed64's own last place, which is
// what goal.md asks each function's error to be stated in.
internal static partial class AccuracyReference
{
    // The shift between the two scales: one unit of Fixed64's last place, 2⁻³², is 2⁹⁶ steps of 2⁻¹²⁸.
    private const int LastPlaceShift = FractionBits - Fixed64FractionBits;

    /// <summary>
    /// How far <paramref name="result"/> sits from the <see cref="Fixed64"/> nearest
    /// <paramref name="reference"/>, in units of the last place (2⁻³²). Zero says the result is the one a
    /// correctly rounded function gives; the count is returned as an <see cref="Int128"/> because the
    /// distance between two Fixed64 values can be wider than a <see cref="long"/> holds.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="reference"/> is within its own uncertainty of the midway point between two Fixed64
    /// values, so which of them is nearest cannot be said.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="reference"/> is outside the range a <see cref="Fixed64"/> holds, so it has no nearest
    /// value at all.
    /// </exception>
    public static Int128 ErrorInUlps(Fixed64 result, BigInteger reference) =>
        (Int128)result.Raw - NearestRaw(reference);

    private static long NearestRaw(BigInteger reference)
    {
        // An arithmetic shift of a BigInteger floors, which is what the fraction below is measured up from:
        // it is then never negative and one comparison decides both signs, as DMath.Round does over 2⁻³²
        // steps.
        var floor = reference >> LastPlaceShift;
        var fraction = reference - (floor << LastPlaceShift);
        var midway = BigInteger.One << (LastPlaceShift - 1);

        if (BigInteger.Abs(fraction - midway) <= Uncertainty)
        {
            throw new InvalidOperationException(
                "The reference sits within its own uncertainty of midway between two Fixed64 values, so "
                + "neither of them can be called the nearest. Raise the reference's precision instead.");
        }

        var nearest = fraction < midway ? floor : floor + 1;
        if (nearest < long.MinValue || nearest > long.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(reference),
                "The reference is outside the range a Fixed64 holds, so it has no nearest value.");
        }

        return (long)nearest;
    }
}
