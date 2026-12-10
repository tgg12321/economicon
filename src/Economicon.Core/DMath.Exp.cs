// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace Economicon.Core;

public static partial class DMath
{
    // The whole numbers just outside the ends of what the exponential answers, which are 21.487562597 and
    // -22.873856958. These are not where either end falls: the mantissa decides that, exactly, so neither
    // end is a number found by hand that a later change could leave one step wrong
    // (work/m1-fixed-math/progress.md, T14). What they are for is the reduction below, whose whole number
    // of logarithms of two has to stay inside an int and whose product with the logarithm of two has to
    // stay inside an Int128 - an argument of 2³¹, which Exp takes, would break both.
    private const int JustPastTheLargestLogarithm = 23;

    private const int JustPastTheSmallestLogarithm = -24;

    // log2(e) in the same 2⁻³² steps a Fixed64 counts in. It is accurate to its own last step, so the whole
    // number of logarithms of two it picks can be one out either way; the remainder's two comparisons are
    // what make the reduction's range exact.
    private const long BinaryLogarithmOfE = 6_196_328_019L;

    // The series argument's scale. The series answers e^x - 1, which for an argument under 2⁻⁶ is itself
    // under 2⁻⁵·⁹, so five bits of the word are spare and 68 fraction bits fit where 63 would be the limit
    // for the mantissa itself.
    private const int SeriesFractionBits = 68;

    /// <summary>
    /// e to the power of <paramref name="value"/>, within one unit of the last place (2⁻³²) of the true
    /// result and exact at zero. Measured over the whole range it takes: no result is further than that from
    /// the nearest <see cref="Fixed64"/>, and most are that nearest value. The counts, and why no 64-bit
    /// mantissa can promise the nearest value at the top of the range, are in
    /// work/m1-fixed-math/progress.md, T12.
    /// </summary>
    /// <remarks>
    /// The small end does not throw: below -22.873856958 the true result is under half a step, so zero is
    /// the value a <see cref="Fixed64"/> holds nearest to it and the function returns it. The large end has
    /// no such answer, so it throws.
    /// </remarks>
    /// <exception cref="OverflowException">
    /// <paramref name="value"/> is above 21.487562597, whose result is outside the range a
    /// <see cref="Fixed64"/> holds.
    /// </exception>
    public static Fixed64 Exp(Fixed64 value)
    {
        if (!TryExp(value, out var exponential))
        {
            ThrowExponentialOverflowed("Exp");
        }

        return exponential;
    }

    /// <summary>
    /// <see cref="Exp"/> for a caller that may not throw: false, and a result of zero, where that one throws.
    /// </summary>
    public static bool TryExp(Fixed64 value, out Fixed64 exponential) =>
        TryExponentialOf((Int128)value.Raw << (LogarithmFractionBits - FractionBits), out exponential);

    /// <summary>
    /// e to the power of <paramref name="logarithm"/>, which counts 2⁻⁹⁶ steps: the shared half of
    /// <see cref="Exp"/> and <see cref="Pow"/>, which reach it with an argument of their own and so meet
    /// without a rounding in between. False, and a result of zero, when the result is past the top of the
    /// range; each caller names itself in the failure it throws.
    /// </summary>
    private static bool TryExponentialOf(Int128 logarithm, out Fixed64 exponential)
    {
        exponential = Fixed64.Zero;
        if (logarithm > (Int128)JustPastTheLargestLogarithm << LogarithmFractionBits)
        {
            return false;
        }

        if (logarithm < (Int128)JustPastTheSmallestLogarithm << LogarithmFractionBits)
        {
            return true;
        }

        var (powerOfTwo, remainder) = ReducedByLogarithmsOfTwo(logarithm);

        // The remainder splits once more: a whole number of 64ths, whose exponential is a table entry, and
        // what is left over, under 2⁻⁶, for the series. e^(a+b) is e^a times e^b, so the two multiply.
        var sixtyFourths = (int)(remainder >> (LogarithmFractionBits - SixtyFourthBits));
        var leftOver = (ulong)(
            (remainder - ((Int128)sixtyFourths << (LogarithmFractionBits - SixtyFourthBits)))
            >> (LogarithmFractionBits - SeriesFractionBits));

        var factor = ExponentialsOfSixtyFourths[sixtyFourths];
        var mantissa = factor + RoundedProduct(factor, ExponentialLessOne(leftOver), SeriesFractionBits);

        var fits = TryStepsOfTheMantissa(mantissa, powerOfTwo, out var steps);
        exponential = Fixed64.FromRaw(steps);

        return fits;
    }

    /// <summary>
    /// <paramref name="logarithm"/> as a whole number of logarithms of two and a remainder in [0, ln 2),
    /// both counted in the 2⁻⁹⁶ steps the constant is held at, which leaves the reduction's own error at
    /// 2⁻⁹¹ even after 33 logarithms are taken out - 2⁻²⁸ of the last place the answer is rounded to.
    /// Taking out whole logarithms of two leaves the result's scale a power of two, which is a shift rather
    /// than a multiplication, and a remainder small enough for one table and one short series.
    /// </summary>
    private static (int PowerOfTwo, Int128 Remainder) ReducedByLogarithmsOfTwo(Int128 logarithm)
    {
        var logarithmOfTwo = (Int128)new UInt128(LogarithmOfTwoHigh, LogarithmOfTwoLow);

        // The product of two 2⁻³² counts carries 64 fraction bits, and an arithmetic shift of a signed value
        // floors, so this is the whole number of logarithms of two at or below the value. The logarithm is
        // taken down to 2⁻³² steps before the multiplication because the product of all 96 of its fraction
        // bits with log2(e) would be past what an Int128 holds; the step it drops there is 1.44 steps of the
        // estimate at most, which the correction below takes out along with log2(e)'s own rounding.
        var powerOfTwo = (int)(
            ((logarithm >> (LogarithmFractionBits - FractionBits)) * BinaryLogarithmOfE) >> 64);
        var remainder = logarithm - (powerOfTwo * logarithmOfTwo);

        // log2(e) is rounded, so the count above can be one out either way. One step of the count is one
        // logarithm of two, which is far more than the rounding can be wrong by, so one correction is
        // always enough.
        if (remainder < 0)
        {
            powerOfTwo--;
            remainder += logarithmOfTwo;
        }
        else if (remainder >= logarithmOfTwo)
        {
            powerOfTwo++;
            remainder -= logarithmOfTwo;
        }

        return (powerOfTwo, remainder);
    }

    /// <summary>
    /// e to the power of <paramref name="leftOver"/>, less one, in the same 2⁻⁶⁸ steps: the Taylor series of
    /// the exponential in Horner's form (MPFR, section 4.4). Eight terms is what the argument's size asks
    /// for exactly: it is under 2⁻⁶, so the ninth term is under 2⁻⁷²·⁵ of the answer, a thousandth of its
    /// last place, while dropping the eighth would put 0.8 of a last place back and break the bound
    /// (work/m1-fixed-math/progress.md, T12).
    /// </summary>
    private static ulong ExponentialLessOne(ulong leftOver)
    {
        var reciprocals = FactorialReciprocals;
        var sum = reciprocals[^1];
        for (var term = reciprocals.Length - 2; term >= 0; term--)
        {
            sum = reciprocals[term] + RoundedProduct(leftOver, sum, SeriesFractionBits);
        }

        return RoundedProduct(leftOver, sum, MantissaFractionBits);
    }

    /// <summary>
    /// The 2⁻³² steps of 2 to the power of <paramref name="powerOfTwo"/> times the value
    /// <paramref name="mantissa"/> counts in 2⁻⁶³ steps, rounded to the nearest step with one exactly midway
    /// going to the even neighbour (goal.md, Decisions already made). This is where both ends of what the
    /// exponential answers are decided: false, and no steps, for a result past the top.
    /// </summary>
    private static bool TryStepsOfTheMantissa(ulong mantissa, int powerOfTwo, out long steps)
    {
        steps = 0;

        // A mantissa in [1, 2) at 2⁻⁶³ against a result at 2⁻³² times 2^powerOfTwo: the scales are 31 less
        // the power apart. The two whole numbers TryExponentialOf keeps the logarithm inside leave the power
        // between -35 and 34, so the shift is between -3 and 66, and the three cases below cover the ends.
        var shift = 31 - powerOfTwo;
        if (shift <= 0)
        {
            // The mantissa is at least one, so the result is at least 2³¹ and no Fixed64 holds it.
            return false;
        }

        if (shift >= 65)
        {
            // The mantissa is under two, so the result is under half a step and zero is the nearest value.
            return true;
        }

        if (shift == 64)
        {
            // The one shift a ulong cannot take, its count being read modulo 64. Here the mantissa's own one
            // is exactly half a step of the result, so the answer is one step unless the mantissa is exactly
            // that one - the tie, which goes to the even neighbour, zero.
            steps = mantissa > MantissaOne ? 1 : 0;
            return true;
        }

        var rounded = mantissa >> shift;
        var dropped = mantissa & ((1UL << shift) - 1);
        var half = 1UL << (shift - 1);

        if (dropped > half || (dropped == half && (rounded & 1) != 0))
        {
            rounded++;
        }

        // The rounding is what can carry the count past the top: a shift of one leaves it just inside, and
        // adding a step to the highest mantissa there is takes it one past.
        if (rounded > long.MaxValue)
        {
            return false;
        }

        steps = (long)rounded;
        return true;
    }

    /// <summary>
    /// e to the power of each whole number of 64ths the remainder can carry, at 2⁻⁶³. The last is 44/64,
    /// the highest below the logarithm of two, and its exponential is just under two, so every entry needs
    /// its one bit above the point. Each is the true value rounded half to even over exact integers, and
    /// <c>DMathExpTests</c> holds all 45 to the reference at the arguments where the table is the whole
    /// answer.
    /// </summary>
    /// <remarks>
    /// Read once per call and never written, which is why a field holds it rather than a
    /// <see cref="ReadOnlySpan{T}"/> property: the compiler only lays a span of constants out in the
    /// assembly for single-byte types, and for a span of <see cref="ulong"/> it hands out a fresh array on
    /// every call - 144 bytes a call across the two tables here, which the allocation test caught. The
    /// field is an <see cref="ImmutableArray{T}"/> because a static array's elements can be changed
    /// through it, which ECON0102 reports: this one is a constant, and the wrapper is what says so.
    /// </remarks>
    private static readonly ImmutableArray<ulong> ExponentialsOfSixtyFourths =
    [
        0x8000000000000000, 0x8204055AAEF1C8BD, 0x84102B00893F64C7,
        0x862491B414F45E15, 0x88415ABBE9A76BEB, 0x8A66A7E4C4E6B22B,
        0x8C949B83A7066B45, 0x8ECB5877F873C9E9, 0x910B022DB7AE67CE,
        0x9353BC9FB00B215B, 0x95A5AC59B963CA81, 0x9800F67B00D7B806,
        0x9A65C0B85AC1A96A, 0x9CD4315E9E0832FC, 0x9F4C6F5508EE5D52,
        0xA1CEA21FAF8AC772, 0xA45AF1E1F40C333B, 0xA6F1876108F3009E,
        0xA9928C067D67BB65, 0xAC3E29E2D3D7813B, 0xAEF48BB022FFA9DB,
        0xB1B5DCD4C192C269, 0xB4824965FCA1967F, 0xB759FE2AD8F3ADA5,
        0xBA3D289EDF7B5312, 0xBD2BF6F4F511EF1A, 0xC026981A3DAA2E5D,
        0xC32D3BB90B262A0B, 0xC640123BD8007EE1, 0xC95F4CD04DF7FDBA,
        0xCC8B1D6A58EE609C, 0xCFC3B6C7462B3283, 0xD3094C70F034DE4C,
        0xD65C12C0F772A299, 0xD9BC3EE407CAF517, 0xDD2A06DD2B72AF4B,
        0xE0A5A1892B223222, 0xE42F46A1FBE683DD, 0xE7C72EC23AC545BF,
        0xEB6D9368B66B3BF2, 0xEF22AEFC071E02E5, 0xF2E6BCCE352A7191,
        0xF6B9F9206E0A0FC4, 0xFA9CA126C87AF32C, 0xFE8EF30C17C644E9,
    ];

    /// <summary>
    /// One over each of the first eight factorials, at 2⁻⁶³: the coefficients of the series above, in
    /// order, so the first is one over one factorial. A field, and an <see cref="ImmutableArray{T}"/>,
    /// for the same reasons as the table above.
    /// </summary>
    private static readonly ImmutableArray<ulong> FactorialReciprocals =
    [
        0x8000000000000000, 0x4000000000000000, 0x1555555555555555,
        0x0555555555555555, 0x0111111111111111, 0x002D82D82D82D82E,
        0x0006806806806807, 0x0000D00D00D00D01,
    ];

    // The function name is passed in rather than written here, as DMath's other shared guards do it: Exp and
    // Pow reach the same arithmetic and each failure names the one the caller asked for.
    [DoesNotReturn]
    private static void ThrowExponentialOverflowed(string function) =>
        throw new OverflowException(
            $"DMath {function} overflowed: e to the power it reaches is outside the range a Fixed64 holds, "
            + "which runs to just under 2.147483648 billion.");
}
