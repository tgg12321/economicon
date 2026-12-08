// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// What says the reference itself is right: values it must give exactly, published digits of the constants it
/// has to reach, and identities that reach the same result another way.
/// </summary>
public class AccuracyReferenceTests
{
    // Decimal expansion of the square root of 2, the 60 digits of https://oeis.org/A002193 (read
    // 2026-12-08). The reference carries 128 fraction bits, about 38 decimal places, so these digits decide
    // every bit of it.
    private const string SquareRootOfTwo = "1.41421356237309504880168872420969807856967187537694807317667";

    // Decimal expansion of e, the 105 digits of https://oeis.org/A001113 (read 2026-12-08).
    private const string E =
        "2.71828182845904523536028747135266249775724709369995957496696762772407663035354759457138217852516642742746";

    // Decimal expansion of the natural logarithm of 2, the 99 digits of https://oeis.org/A002162 (read
    // 2026-12-08).
    private const string LogarithmOfTwo =
        "0.693147180559945309417232121458176568075500134360255254120680009493393621969694715605863326996418687";

    // What an identity between reference values is held to, in steps of 2⁻¹²⁸. An identity multiplies the
    // values' own uncertainties by each other's magnitude, so it cannot be held to the uncertainty itself;
    // 2¹⁰ steps covers every case below and still pins 118 of the reference's 128 bits. The tight check on
    // the reference's own accuracy is the published digits above.
    private const int IdentityTolerance = 1 << 10;

    // Perfect squares, whose root the reference must hold exactly: zero and one, four, 2¼ (a root with a
    // fraction), and the largest square a Fixed64 holds, 46340².
    [TestCase(0L, 0L)]
    [TestCase(1L << 32, 1L << 32)]
    [TestCase(4L << 32, 2L << 32)]
    [TestCase(9L << 30, 3L << 31)]
    [TestCase(2147395600L << 32, 46340L << 32)]
    public void Sqrt_OfAPerfectSquare_IsItsRootExactly(long raw, long expectedRaw)
    {
        var expected = (BigInteger)expectedRaw << (AccuracyReference.FractionBits - 32);

        Assert.That(AccuracyReference.Sqrt(Fixed64.FromRaw(raw)), Is.EqualTo(expected));
    }

    [Test]
    public void Sqrt_OfTwo_IsThePublishedDigits()
    {
        var published = AtReferenceScale(SquareRootOfTwo);

        Assert.That(
            BigInteger.Abs(AccuracyReference.Sqrt((Fixed64)2) - published),
            Is.LessThanOrEqualTo((BigInteger)AccuracyReference.Uncertainty));
    }

    // Squaring the root again has to give back the value it was taken of. Squaring doubles the root's own
    // relative error, so the round trip can be out by about twice the root's magnitude in steps; 2¹⁷ covers
    // the largest root a Fixed64 holds and still pins 110 of the reference's 128 bits.
    [TestCase(2L << 32)]
    [TestCase(3L << 32)]
    [TestCase(1L)]
    [TestCase(long.MaxValue)]
    public void Sqrt_SquaredAgain_IsTheValueItWasTakenOf(long raw)
    {
        var root = AccuracyReference.Sqrt(Fixed64.FromRaw(raw));
        var squared = root * root >> AccuracyReference.FractionBits;
        var value = (BigInteger)raw << (AccuracyReference.FractionBits - 32);

        Assert.That(BigInteger.Abs(squared - value), Is.LessThanOrEqualTo((BigInteger)(1 << 17)));
    }

    [Test]
    public void Sqrt_OfANegativeValue_ThrowsNamingTheReference()
    {
        Assert.That(
            () => AccuracyReference.Sqrt(Fixed64.FromRaw(-1)),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("reference Sqrt"));
    }

    [Test]
    public void Exp_OfZero_IsOneExactly()
    {
        Assert.That(AccuracyReference.Exp(Fixed64.Zero), Is.EqualTo(AccuracyReference.One));
    }

    [Test]
    public void Exp_OfOne_IsThePublishedDigitsOfE()
    {
        var published = AtReferenceScale(E);

        Assert.That(
            BigInteger.Abs(AccuracyReference.Exp(Fixed64.One) - published),
            Is.LessThanOrEqualTo((BigInteger)AccuracyReference.Uncertainty));
    }

    // e to the sum is e to each multiplied together, which reaches the same result through three separate
    // runs of the series.
    [Test]
    public void Exp_OfASum_IsTheProductOfTheExponentialOfEachPart()
    {
        var half = Fixed64.FromRaw(1L << 31);
        var product = AccuracyReference.Exp((Fixed64)3) * AccuracyReference.Exp(half)
            >> AccuracyReference.FractionBits;

        Assert.That(
            BigInteger.Abs(AccuracyReference.Exp((Fixed64)3 + half) - product),
            Is.LessThanOrEqualTo((BigInteger)IdentityTolerance));
    }

    // A negative argument takes the reciprocal rather than summing an alternating series, so this is the
    // check on the one branch the series itself does not cover.
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(-7)]
    public void Exp_TimesTheExponentialOfTheSameValueNegated_IsOne(int whole)
    {
        var value = (Fixed64)whole;
        var product = AccuracyReference.Exp(value) * AccuracyReference.Exp(-value)
            >> AccuracyReference.FractionBits;

        Assert.That(
            BigInteger.Abs(product - AccuracyReference.One),
            Is.LessThanOrEqualTo((BigInteger)IdentityTolerance));
    }

    // Far past any argument whose result a Fixed64 could hold: the reference refuses rather than summing a
    // series nobody can use the result of.
    [TestCase(25)]
    [TestCase(-25)]
    [TestCase(int.MaxValue)]
    public void Exp_OfAnArgumentNowhereNearTheRange_ThrowsNamingTheReference(int whole)
    {
        Assert.That(
            () => AccuracyReference.Exp((Fixed64)whole),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("reference Exp"));
    }

    [Test]
    public void Log_OfOne_IsZeroExactly()
    {
        Assert.That(AccuracyReference.Log(Fixed64.One), Is.EqualTo(BigInteger.Zero));
    }

    [Test]
    public void Log_OfTwo_IsThePublishedDigits()
    {
        var published = AtReferenceScale(LogarithmOfTwo);

        Assert.That(
            BigInteger.Abs(AccuracyReference.Log((Fixed64)2) - published),
            Is.LessThanOrEqualTo((BigInteger)AccuracyReference.Uncertainty));
    }

    // A half is one over two, so its logarithm is the logarithm of two negated - and exactly so, because
    // both are a whole number of logarithms of two and nothing else.
    [Test]
    public void Log_OfAHalf_IsTheLogarithmOfTwoNegated()
    {
        var half = Fixed64.FromRaw(1L << 31);

        Assert.That(AccuracyReference.Log(half), Is.EqualTo(-AccuracyReference.Log((Fixed64)2)));
    }

    // The logarithm of a product is the sum of the logarithms, over values that are not powers of two, so
    // the mantissa's series carries the result rather than the logarithm of two alone.
    [TestCase(3, 5, 15)]
    [TestCase(7, 9, 63)]
    public void Log_OfAProduct_IsTheSumOfTheLogarithmOfEachFactor(int left, int right, int product)
    {
        var summed = AccuracyReference.Log((Fixed64)left) + AccuracyReference.Log((Fixed64)right);

        Assert.That(
            BigInteger.Abs(AccuracyReference.Log((Fixed64)product) - summed),
            Is.LessThanOrEqualTo((BigInteger)AccuracyReference.Uncertainty * 3));
    }

    [TestCase(0L)]
    [TestCase(-1L)]
    [TestCase(long.MinValue)]
    public void Log_OfZeroOrANegativeValue_ThrowsNamingTheReference(long raw)
    {
        Assert.That(
            () => AccuracyReference.Log(Fixed64.FromRaw(raw)),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("reference Log"));
    }

    /// <summary>
    /// A decimal expansion as a count of the reference's own steps, rounded to the nearest one. The published
    /// digits are exact and this conversion is exact up to that one rounding, so a comparison against it is a
    /// comparison against the constant itself.
    /// </summary>
    private static BigInteger AtReferenceScale(string expansion)
    {
        var point = expansion.IndexOf('.', StringComparison.Ordinal);
        var digits = BigInteger.Parse(expansion.Remove(point, 1), CultureInfo.InvariantCulture);
        var scale = BigInteger.Pow(10, expansion.Length - point - 1);
        var numerator = digits << AccuracyReference.FractionBits;

        return (numerator + (scale / 2)) / scale;
    }
}
