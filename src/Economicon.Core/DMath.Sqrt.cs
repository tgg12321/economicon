// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Economicon.Core;

public static partial class DMath
{
    // The square root of raw·2⁻³² in the same 2⁻³² steps is the integer square root of raw·2³², which puts
    // 16 pairs of zero bits below raw's own and makes the radicand 32 bits wider than the value.
    private const int PairsOfTrailingZeros = FractionBits / 2;

    /// <summary>
    /// The square root of <paramref name="value"/>, correctly rounded: the result is the nearest
    /// <see cref="Fixed64"/> to the true root, and exact where the true root is one. No root can fall exactly
    /// midway between two of them, so the ties-to-even rule the rest of the type rounds by is never reached
    /// here: a tie would need the radicand to be a quarter past a square, and it counts whole steps.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="value"/> is negative, which has no real square root.
    /// </exception>
    public static Fixed64 Sqrt(Fixed64 value)
    {
        if (!TrySqrt(value, out var root))
        {
            ThrowSqrtOutsideItsDomain(nameof(value));
        }

        return root;
    }

    /// <summary>
    /// <see cref="Sqrt"/> for a caller that may not throw: false, and a root of zero, where that one throws.
    /// </summary>
    public static bool TrySqrt(Fixed64 value, out Fixed64 root)
    {
        if (value.Raw < 0)
        {
            root = Fixed64.Zero;
            return false;
        }

        // Zero on its own: the alignment below needs a bit to align to, and the root of zero is zero.
        if (value.Raw == 0)
        {
            root = Fixed64.Zero;
            return true;
        }

        // The radicand is at most 95 bits, so its root is at most 48 and the remainder below at most twice
        // that: Sqrt is the one function here with no result that can leave the range, and so nothing to
        // check. The radicand's low 32 bits being zero is what keeps the bit feed a ulong - raw's own bits,
        // aligned to an even position so the pairs line up, and then the trailing zeros the shift leaves.
        var pairsOfValue = (64 - BitOperations.LeadingZeroCount((ulong)value.Raw) + 1) / 2;
        var remaining = (ulong)value.Raw << (64 - (2 * pairsOfValue));

        ulong steps = 0;
        ulong remainder = 0;
        for (var pairs = pairsOfValue + PairsOfTrailingZeros; pairs > 0; pairs--)
        {
            // The schoolbook square root in base four: one root bit per pair of radicand bits, and the bit
            // is 1 exactly when the remainder covers (2·root + 1)² - (2·root)², which is 4·root + 1.
            remainder = (remainder << 2) | (remaining >> 62);
            remaining <<= 2;

            var trial = (steps << 2) | 1;

            // Written as a borrow rather than as an if: over values drawn across the whole range the
            // comparison goes either way about half the time and is mispredicted on about every other pair,
            // which cost 91.6 ns a call against 39.2 ns for this form, measured the same way
            // (work/m1-fixed-math/progress.md, T11).
            var difference = remainder - trial;
            var borrow = (ulong)((long)difference >> 63);
            remainder = difference + (borrow & trial);
            steps = (steps << 1) | (~borrow & 1);
        }

        // The loop leaves the step at or below the true root, and the part of the radicand it did not cover.
        // The true root is past the midway point exactly when that part is more than the root itself: the
        // square of root + ½ is root² + root + ¼, so a remainder of root + 1 or more is what clears it - and
        // a remainder of exactly root + ¼, the one that would be a tie, is not a whole number of steps.
        root = Fixed64.FromRaw((long)(remainder > steps ? steps + 1 : steps));
        return true;
    }

    // The parameter name is passed in rather than written here, as DMath's other guards do it: the name an
    // ArgumentOutOfRangeException carries has to be a parameter of the method that throws it.
    [DoesNotReturn]
    private static void ThrowSqrtOutsideItsDomain(string parameter) =>
        throw new ArgumentOutOfRangeException(
            parameter,
            "DMath Sqrt of a negative value: no real number squares to it.");
}
