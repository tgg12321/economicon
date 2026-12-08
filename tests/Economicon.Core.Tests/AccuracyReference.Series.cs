// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;

namespace Economicon.Core.Tests;

// The arithmetic the four functions are built from: binary fixed point on BigIntegers, every series summed at
// twice the reference's fraction bits so that its own roundings stay far below the step the result is rounded
// to. Only shifts, multiplications and divisions of exact integers are used, so each step's error is at most
// one step of the working scale and the sum of them is bounded by the term count (MPFR, The MPFR Library:
// Algorithms and Proofs, section 2.1).
internal static partial class AccuracyReference
{
    private const int WorkingFractionBits = 2 * FractionBits;

    private static readonly BigInteger WorkingOne = BigInteger.One << WorkingFractionBits;

    // The logarithm of 2, as twice the inverse hyperbolic tangent of a third. Summed here rather than written
    // out as digits: a constant copied from a table is one more thing that can be wrong, and the series is
    // held to the published digits by its own test.
    private static readonly BigInteger WorkingLog2 = WorkingTwiceAtanh(WorkingOne / 3);

    /// <summary>The largest whole number of 2⁻¹²⁸ steps at or below the square root of <paramref name="value"/>.</summary>
    private static BigInteger IntegerSquareRoot(BigInteger value)
    {
        if (value.IsZero)
        {
            return BigInteger.Zero;
        }

        // Newton's method from an estimate above the root: each step at least halves the error and the
        // sequence decreases, so the first step that does not fall is the floor itself.
        var estimate = BigInteger.One << (int)((value.GetBitLength() / 2) + 1);
        var next = (estimate + (value / estimate)) >> 1;

        while (next < estimate)
        {
            estimate = next;
            next = (estimate + (value / estimate)) >> 1;
        }

        return estimate;
    }

    /// <summary>
    /// e to the power of <paramref name="argument"/>, at the working scale: the Taylor series of the
    /// exponential, summed until a term rounds away to nothing (MPFR, section 4.4). A negative argument takes
    /// the reciprocal of the positive one instead, so no sum ever cancels.
    /// </summary>
    private static BigInteger WorkingExponential(BigInteger argument)
    {
        var magnitude = BigInteger.Abs(argument);
        var term = WorkingOne;
        var sum = WorkingOne;
        var order = 1;

        while (!term.IsZero)
        {
            // Each term is the one before it times the argument over the term's own order, so no factorial
            // has to be held; the terms fall away once the order passes the argument.
            term = (term * magnitude >> WorkingFractionBits) / order;
            sum += term;
            order++;
        }

        return argument.Sign < 0 ? (WorkingOne << WorkingFractionBits) / sum : sum;
    }

    /// <summary>
    /// Twice the inverse hyperbolic tangent of <paramref name="z"/>, at the working scale, which is the
    /// logarithm of (1+z)/(1-z). Its terms are all of one sign, so nothing cancels, and for a
    /// <paramref name="z"/> of a third or less each term is at most a ninth of the one before it.
    /// </summary>
    private static BigInteger WorkingTwiceAtanh(BigInteger z)
    {
        var square = z * z >> WorkingFractionBits;
        var power = z;
        var sum = z;
        var order = 3;

        while (!power.IsZero)
        {
            power = power * square >> WorkingFractionBits;
            sum += power / order;
            order += 2;
        }

        return sum * 2;
    }

    /// <summary>
    /// The natural logarithm of the value whose raw count of 2⁻³² steps is <paramref name="raw"/>, at the
    /// working scale. The value is split into a mantissa between one and two and a power of two: the
    /// mantissa's logarithm comes from the series above, whose argument is then a third at most, and the
    /// power of two contributes whole logarithms of 2.
    /// </summary>
    private static BigInteger WorkingLogarithm(long raw)
    {
        var exponent = (int)((BigInteger)raw).GetBitLength() - 1;
        var mantissa = (BigInteger)raw << (WorkingFractionBits - exponent);
        var z = ((mantissa - WorkingOne) << WorkingFractionBits) / (mantissa + WorkingOne);

        return WorkingTwiceAtanh(z) + ((exponent - Fixed64FractionBits) * WorkingLog2);
    }

    // A Fixed64's exact value at the working scale: its 2⁻³² steps shifted up to 2⁻²⁵⁶ ones.
    private static BigInteger AtWorkingScale(Fixed64 value) =>
        (BigInteger)value.Raw << (WorkingFractionBits - Fixed64FractionBits);

    // A working value rounded to the reference's own scale, which is where the reference's half a step of
    // uncertainty comes from.
    private static BigInteger Rounded(BigInteger working)
    {
        const int shift = WorkingFractionBits - FractionBits;

        return (working + (BigInteger.One << (shift - 1))) >> shift;
    }
}
