// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// The table of bits of 2/pi the trigonometric reduction multiplies by. It is the one constant in the library
/// that cannot be checked by reading it, so it is checked against pi derived independently in the test project
/// (Machin's formula over <see cref="BigInteger"/>, <c>AccuracyReference</c>), bit for bit.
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
}
