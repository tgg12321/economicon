// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// The power series the reference is built from. Each one runs until its next term cannot move the total's
/// last bit, so the result carries the full <see cref="Real.Bits"/> whatever the argument.
/// </summary>
internal static partial class AccuracyReference
{
    /// <summary>
    /// Fraction bits of the two wide constants, pi and two over pi. Reducing an argument as large as
    /// <c>double.MaxValue</c> (two to the 1024) consumes 1024 of them and leaves over 1000 behind, far more
    /// than <see cref="Real.Bits"/> needs.
    /// </summary>
    internal const int WideFractionBits = 2048;

    /// <summary>Guard bits carried through the wide series, where each term truncates by up to one bit.</summary>
    private const int WideGuardBits = 32;

    /// <summary>
    /// Pi by Machin's formula, pi/4 = 4 atan(1/5) - atan(1/239), which needs nothing but integer division.
    /// </summary>
    private static BigInteger WidePi { get; } =
        (4 * ((4 * WideArctangentOfAUnitFraction(5)) - WideArctangentOfAUnitFraction(239))) >> WideGuardBits;

    public static Real Pi { get; } = Real.FromScaled(WidePi, -WideFractionBits);

    /// <summary>
    /// Two over pi as a wide fixed point, the constant the argument reduction multiplies by. Pi itself is
    /// known to <see cref="WideFractionBits"/> bits, so this is too, and the largest argument a
    /// <c>double</c> holds spends only 1024 of them.
    /// </summary>
    internal static BigInteger TwoOverPi { get; } =
        (BigInteger.One << ((2 * WideFractionBits) + 1)) / WidePi;

    public static Real HalfPi { get; } = Pi.ScaleByPowerOfTwo(-1);

    public static Real QuarterPi { get; } = Pi.ScaleByPowerOfTwo(-2);

    public static Real SixthPi { get; } = Pi / Real.FromInteger(6);

    public static Real Log2 { get; } = TwiceAtanh(Real.One / Real.FromInteger(3));

    public static Real Log10Constant { get; } = Logarithm(Real.FromInteger(10));

    public static Real SquareRootOf3 { get; } = Real.Sqrt(Real.FromInteger(3));

    /// <summary>tan(pi/12), the largest argument the arctangent series is asked for.</summary>
    private static Real TangentOfATwelfthTurn { get; } = Real.FromInteger(2) - SquareRootOf3;

    /// <summary>
    /// How many quarter turns <paramref name="x"/> stands at, counted modulo four, and the remainder left
    /// over, no larger than a quarter turn. The argument keeps every bit it has: Payne and Hanek's
    /// reduction multiplies the whole significand by a two over pi wide enough to outlast it, so the
    /// remainder still carries its own last bits where the argument lands a hair from a multiple of a
    /// quarter turn and every leading bit cancels.
    /// </summary>
    public static (int Quadrant, Real Remainder) QuarterTurns(double x)
    {
        GuardFinite(x, nameof(x));
        var argument = Real.FromDouble(x);

        // Inside the first quarter turn there is nothing to reduce, and passing it straight through keeps
        // the argument exact, which is the whole range the simulation actually asks for.
        if (argument.Abs() <= QuarterPi)
        {
            return (0, argument);
        }

        var fractionBits = WideFractionBits - argument.Exponent;
        var quarters = argument.Significand * TwoOverPi;
        var whole = (quarters + (BigInteger.One << (fractionBits - 1))) >> fractionBits;
        var remainder = Real.FromScaled(quarters - (whole << fractionBits), -fractionBits) * HalfPi;
        return ((int)(whole & 3), remainder);
    }

    /// <summary>
    /// The exponential, reduced to a remainder no larger than half a doubling so the series converges in
    /// under eighty terms however large the argument.
    /// </summary>
    public static Real Exponential(Real x)
    {
        if (x.Abs() > Real.FromInteger(LargestExponent))
        {
            throw new ArgumentOutOfRangeException(
                nameof(x),
                x.ToDouble(),
                $"The reference's exponential takes arguments of at most {LargestExponent} in size.");
        }

        if (x.IsZero)
        {
            return Real.One;
        }

        var doublings = (int)NearestWhole(x / Log2);
        var remainder = x - (Real.FromInteger(doublings) * Log2);

        var total = Real.One;
        var term = Real.One;
        for (var k = 1; !Negligible(term, total); k++)
        {
            term = term * remainder / Real.FromInteger(k);
            total += term;
        }

        return total.ScaleByPowerOfTwo(doublings);
    }

    /// <summary>
    /// The natural logarithm, by splitting off the powers of two so the series sees a mantissa in [1, 2)
    /// and an argument no larger than a third.
    /// </summary>
    public static Real Logarithm(Real x)
    {
        if (x.Sign <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(x), x.ToDouble(), "A logarithm needs an argument above zero.");
        }

        var powers = x.Exponent + Real.Bits - 1;
        var mantissa = x.ScaleByPowerOfTwo(-powers);
        return TwiceAtanh((mantissa - Real.One) / (mantissa + Real.One))
            + (Real.FromInteger(powers) * Log2);
    }

    /// <summary>Twice the inverse hyperbolic tangent, the series every logarithm here is built on.</summary>
    public static Real TwiceAtanh(Real z)
    {
        var square = z * z;
        var total = z;
        var term = z;
        for (var k = 1; !Negligible(term, total); k++)
        {
            term = term * square;
            total += term / Real.FromInteger((2 * k) + 1);
        }

        return total.ScaleByPowerOfTwo(1);
    }

    /// <summary>Sine of a remainder no larger than a quarter turn.</summary>
    public static Real Sine(Real r)
    {
        var square = r * r;
        var total = r;
        var term = r;
        for (var k = 1; !Negligible(term, total); k++)
        {
            term = -(term * square) / Real.FromInteger((2L * k) * ((2 * k) + 1));
            total += term;
        }

        return total;
    }

    /// <summary>Cosine of a remainder no larger than a quarter turn.</summary>
    public static Real Cosine(Real r)
    {
        var square = r * r;
        var total = Real.One;
        var term = Real.One;
        for (var k = 1; !Negligible(term, total); k++)
        {
            term = -(term * square) / Real.FromInteger(((2L * k) - 1) * (2 * k));
            total += term;
        }

        return total;
    }

    /// <summary>
    /// The arctangent series, which converges fast only for small arguments; callers reduce first.
    /// </summary>
    public static Real ArctangentSeries(Real t)
    {
        var square = t * t;
        var total = t;
        var term = t;
        for (var k = 1; !Negligible(term, total); k++)
        {
            term = -(term * square);
            total += term / Real.FromInteger((2 * k) + 1);
        }

        return total;
    }

    /// <summary>
    /// The arctangent over the whole line, reduced through the reciprocal and then through the tangent
    /// subtraction formula until the argument is at most tan(pi/12), where the series needs eighty terms.
    /// </summary>
    public static Real Arctangent(Real t)
    {
        if (t.Sign < 0)
        {
            return -Arctangent(-t);
        }

        if (t > Real.One)
        {
            return HalfPi - Arctangent(Real.One / t);
        }

        if (t > TangentOfATwelfthTurn)
        {
            return SixthPi + ArctangentSeries(((t * SquareRootOf3) - Real.One) / (SquareRootOf3 + t));
        }

        return ArctangentSeries(t);
    }

    /// <summary>A term below the last bit of the total, with two bits to spare, cannot change it.</summary>
    private static bool Negligible(Real term, Real total) =>
        term.IsZero || (!total.IsZero && term.Exponent + Real.Bits + 2 < total.Exponent);

    private static BigInteger NearestWhole(Real value)
    {
        if (value.IsZero)
        {
            return BigInteger.Zero;
        }

        if (value.Exponent >= 0)
        {
            return value.Significand << value.Exponent;
        }

        var magnitude = BigInteger.Abs(value.Significand);
        var shift = -value.Exponent;
        var whole = (magnitude + (BigInteger.One << (shift - 1))) >> shift;
        return value.Sign < 0 ? -whole : whole;
    }

    /// <summary>
    /// The arctangent of one over <paramref name="denominator"/> as a wide fixed point, by its alternating
    /// series. Integer division truncates, so the result carries <see cref="WideGuardBits"/> spare bits.
    /// </summary>
    private static BigInteger WideArctangentOfAUnitFraction(int denominator)
    {
        var square = (BigInteger)denominator * denominator;
        var power = (BigInteger.One << (WideFractionBits + WideGuardBits)) / denominator;
        var total = BigInteger.Zero;
        for (var k = 0; !power.IsZero; k++)
        {
            var term = power / ((2 * k) + 1);
            total += (k & 1) == 0 ? term : -term;
            power /= square;
        }

        return total;
    }
}
