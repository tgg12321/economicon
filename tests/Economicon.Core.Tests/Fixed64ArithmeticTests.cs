// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class Fixed64ArithmeticTests
{
    [TestCaseSource(typeof(Fixed64Reference), nameof(Fixed64Reference.RawPairs))]
    public void Add_TwoValues_IsTheirExactSumOrThrowsNamingAdd(long leftRaw, long rightRaw)
    {
        var left = Fixed64.FromRaw(leftRaw);
        var right = Fixed64.FromRaw(rightRaw);

        Assert.That(() => (left + right).Raw, Fixed64Reference.TheResultOf((Int128)leftRaw + rightRaw, "add"));
    }

    [TestCaseSource(typeof(Fixed64Reference), nameof(Fixed64Reference.RawPairs))]
    public void Subtract_TwoValues_IsTheirExactDifferenceOrThrowsNamingSubtract(long leftRaw, long rightRaw)
    {
        var left = Fixed64.FromRaw(leftRaw);
        var right = Fixed64.FromRaw(rightRaw);

        Assert.That(
            () => (left - right).Raw, Fixed64Reference.TheResultOf((Int128)leftRaw - rightRaw, "subtract"));
    }

    [TestCaseSource(typeof(Fixed64Reference), nameof(Fixed64Reference.Raws))]
    public void Negate_AValue_IsItsExactNegationOrThrowsNamingNegate(long raw)
    {
        var value = Fixed64.FromRaw(raw);

        Assert.That(() => (-value).Raw, Fixed64Reference.TheResultOf(-(Int128)raw, "negate"));
    }

    // The exact boundary, with the whole message: an overflow has to say which operation could not hold its
    // result, because the stack of a sim tick says nothing a player or a modder can act on.
    [Test]
    public void Add_TheHighestValueAndTheSmallestStep_ThrowsNamingAdd()
    {
        Assert.That(
            () => Fixed64.MaxValue + Fixed64.Epsilon,
            Throws.TypeOf<OverflowException>().With.Message.EqualTo(
                "Fixed64 add overflowed: the exact result is outside the range a Fixed64 holds."));
    }

    [Test]
    public void Subtract_TheLowestValueAndTheSmallestStep_ThrowsNamingSubtract()
    {
        Assert.That(
            () => Fixed64.MinValue - Fixed64.Epsilon,
            Throws.TypeOf<OverflowException>().With.Message.EqualTo(
                "Fixed64 subtract overflowed: the exact result is outside the range a Fixed64 holds."));
    }

    [Test]
    public void Negate_TheLowestValue_ThrowsNamingNegate()
    {
        Assert.That(
            () => -Fixed64.MinValue,
            Throws.TypeOf<OverflowException>().With.Message.EqualTo(
                "Fixed64 negate overflowed: the exact result is outside the range a Fixed64 holds."));
    }
}
