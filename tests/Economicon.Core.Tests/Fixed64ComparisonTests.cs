// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class Fixed64ComparisonTests
{
    [TestCase(0L, 0)]
    [TestCase(1L, 1)]
    [TestCase(-1L, 0)]
    [TestCase(long.MaxValue, int.MinValue)]
    [TestCase(long.MinValue, int.MinValue)]
    public void GetHashCode_RawBits_HasAnExactStableValue(long raw, int expected)
    {
        Assert.That(Fixed64.FromRaw(raw).GetHashCode(), Is.EqualTo(expected));
    }

    [TestCaseSource(typeof(Fixed64Reference), nameof(Fixed64Reference.RawPairs))]
    public void Equals_TwoValues_AgreesWithTheirRawBits(long leftRaw, long rightRaw)
    {
        var left = Fixed64.FromRaw(leftRaw);
        var right = Fixed64.FromRaw(rightRaw);

        Assert.That(
            (left.Equals(right), left == right, left != right),
            Is.EqualTo((leftRaw == rightRaw, leftRaw == rightRaw, leftRaw != rightRaw)));
    }

    [TestCaseSource(typeof(Fixed64Reference), nameof(Fixed64Reference.RawPairs))]
    public void CompareTo_TwoValues_OrdersThemAsTheirRawBitsDo(long leftRaw, long rightRaw)
    {
        var left = Fixed64.FromRaw(leftRaw);
        var right = Fixed64.FromRaw(rightRaw);

        Assert.That(
            (Math.Sign(left.CompareTo(right)), left < right, left <= right, left > right, left >= right),
            Is.EqualTo((
                Math.Sign(leftRaw.CompareTo(rightRaw)),
                leftRaw < rightRaw,
                leftRaw <= rightRaw,
                leftRaw > rightRaw,
                leftRaw >= rightRaw)));
    }

    [Test]
    public void Equals_ADifferentKindOfValue_IsFalse()
    {
        Assert.That(Fixed64.One.Equals("1"), Is.False);
    }

    [Test]
    public void GetHashCode_TwoValuesWithTheSameBits_IsTheSame()
    {
        var one = Fixed64.One;
        var alsoOne = Fixed64.FromRaw(1L << 32);

        Assert.That(one.GetHashCode(), Is.EqualTo(alsoOne.GetHashCode()));
    }

    // Without this, a hash that ignored the value and returned a constant would pass the test above and put
    // every price in one bucket. Zero and one are chosen deliberately: a long folds its two halves together,
    // so some pairs of different values do hash alike and these two do not.
    [Test]
    public void GetHashCode_ZeroAndOne_DiffersBetweenThem()
    {
        Assert.That(Fixed64.Zero.GetHashCode(), Is.Not.EqualTo(Fixed64.One.GetHashCode()));
    }
}
