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
