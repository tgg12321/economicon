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

    // The largest argument the exponential takes. Q32.32 holds about ±2.1 billion, and e²⁴ is 26 billion, so
    // every argument whose result a Fixed64 could hold is well inside this: past it the reference refuses
    // rather than returning a number no caller can use.
    private const int ExponentLimit = 24;

    /// <summary>One, as a reference value.</summary>
    public static BigInteger One => BigInteger.One << FractionBits;

    /// <summary>
    /// The square root, which is exact to the step below the true one: an integer square root over exact
    /// integers, with no series and nothing approximated on the way.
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

        // The root of raw·2⁻³² at 2⁻¹²⁸ steps is the root of raw shifted up by 2·128-32 bits, so one integer
        // square root gives the whole result.
        return IntegerSquareRoot((BigInteger)value.Raw << ((2 * FractionBits) - Fixed64FractionBits));
    }

    /// <summary>e to the power of <paramref name="value"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="value"/> is further from zero than the largest argument whose result is anywhere near
    /// the range a <see cref="Fixed64"/> holds.
    /// </exception>
    public static BigInteger Exp(Fixed64 value)
    {
        var argument = AtWorkingScale(value);
        GuardTheExponent(argument, nameof(value), "Exp");

        return Rounded(WorkingExponential(argument));
    }

    /// <summary>The natural logarithm of <paramref name="value"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="value"/> is zero or negative, which has no real logarithm.
    /// </exception>
    public static BigInteger Log(Fixed64 value)
    {
        if (value.Raw <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                "The reference Log is defined above zero; zero and negative values have no real logarithm.");
        }

        return Rounded(WorkingLogarithm(value.Raw));
    }

    /// <summary>
    /// <paramref name="value"/> raised to the power of <paramref name="exponent"/>, as the exponential of the
    /// exponent times the logarithm. The logarithm is taken at the working scale and only the result is
    /// rounded, so the exponent cannot multiply up a rounding this reference made: the exponential turns an
    /// error in its argument into one the size of the result times it (MPFR, section 2.8), and the working
    /// scale leaves 96 bits in hand for that.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="value"/> is zero or negative, which has no real logarithm, or the exponent times that
    /// logarithm is past what <see cref="Exp"/> takes.
    /// </exception>
    public static BigInteger Pow(Fixed64 value, Fixed64 exponent)
    {
        if (value.Raw <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                "The reference Pow is defined above zero; zero and negative bases have no real logarithm.");
        }

        var argument = WorkingLogarithm(value.Raw) * AtWorkingScale(exponent) >> WorkingFractionBits;
        GuardTheExponent(argument, nameof(exponent), "Pow");

        return Rounded(WorkingExponential(argument));
    }

    private static void GuardTheExponent(BigInteger argument, string parameter, string function)
    {
        if (BigInteger.Abs(argument) <= ExponentLimit * WorkingOne)
        {
            return;
        }

        // The parameter name is passed in because the name an ArgumentOutOfRangeException carries has to be a
        // parameter of the method that threw it, which this helper is not.
        throw new ArgumentOutOfRangeException(
            parameter,
            $"The reference {function} takes an exponent of at most {ExponentLimit} away from zero; past "
            + "that no result is anywhere near the range a Fixed64 holds.");
    }
}
