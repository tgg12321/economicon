// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// The table of bits of 2/pi the trigonometric reduction multiplies by, and the corners the arc tangent's
/// reduction lands on. They are the constants in the library that cannot be checked by reading them, so each
/// is checked against the same quantity derived independently in the test project (Machin's formula over
/// <see cref="BigInteger"/>, <c>AccuracyReference</c>).
/// </summary>
public class ReductionTests
{
    [Test]
    public void TheTableOfTwoOverPi_HoldsTheBitsDerivedFromPiItself()
    {
        var derived = AccuracyReference.TwoOverPi;

        // The table leads with two zero limbs, so a window may start up to 127 bits before the first bit of
        // 2/pi; the rest holds the fraction's bits from the first, most significant limb down.
        Assert.That(FMath.TwoOverPiBits[0], Is.Zero);
        Assert.That(FMath.TwoOverPiBits[1], Is.Zero);
        for (var limb = 2; limb < FMath.TwoOverPiBits.Length; limb++)
        {
            var expected = (ulong)((derived >> (AccuracyReference.WideFractionBits - (64 * (limb - 1))))
                & ulong.MaxValue);

            Assert.That(FMath.TwoOverPiBits[limb], Is.EqualTo(expected), $"limb {limb}");
        }
    }

    /// <summary>
    /// The widest argument is 2^1024, and the reduction needs the bits of 2/pi from one place above its
    /// leading bit down to 137 places below the last bit of the product, which is where the dropped tail stops
    /// mattering to a double result.
    /// </summary>
    [Test]
    public void TheTableOfTwoOverPi_IsWideEnoughForTheLargestArgumentADoubleHolds()
    {
        const int LargestExponentOfADouble = 971;
        const int BitsTheWindowTakes = 192;

        var bitsNeeded = LargestExponentOfADouble + BitsTheWindowTakes;

        Assert.That((FMath.TwoOverPiBits.Length - 2) * 64, Is.GreaterThanOrEqualTo(bitsNeeded));
    }

    /// <summary>
    /// Each corner is the arc tangent of an eighth, held as a pair that carries 105 bits. The series only
    /// ever sees the difference from the nearest corner, so the corner itself is where the answer's accuracy
    /// comes from: a corner wrong in its lower part would tilt every answer in that segment by a last place.
    /// </summary>
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(6)]
    [TestCase(7)]
    [TestCase(8)]
    public void TheCornerOfAnEighth_HoldsItsArcTangentToAHundredAndFiveBits(int eighth)
    {
        // Half a last place of the lower part of a pair, relative to the pair itself: 2^-106.
        const double HalfTheLastPlaceOfAPair = 1.2325951644078309E-32;

        var high = FMath.ArctangentCornerHighs[eighth];
        var low = FMath.ArctangentCornerLows[eighth];
        var reference = AccuracyReference.Arctangent(Real.FromDouble(eighth * 0.125));
        var residual = (reference - Real.FromDouble(high) - Real.FromDouble(low)).Abs().ToDouble();

        Assert.Multiple(() =>
        {
            Assert.That(
                AccuracyReference.ErrorInUlps(high, reference).Abs().ToDouble(),
                Is.LessThanOrEqualTo(0.5),
                "the upper part is the nearest double to the corner");
            Assert.That(
                residual,
                Is.LessThanOrEqualTo(double.Abs(high) * HalfTheLastPlaceOfAPair),
                "the pair carries the corner to 105 bits");
        });
    }
}
