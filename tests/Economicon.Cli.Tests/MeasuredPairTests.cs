// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// One pair's two measured medians, and the two exact comparisons a <see cref="PairedComparison"/> makes of
/// them: ordering two pairs by their ratio, and holding one pair's ratio to the tolerance. Both multiply two
/// times together, which is why both go through 128 bits; these are the cases that prove it.
/// </summary>
public class MeasuredPairTests
{
    [Test]
    public void ByRatio_PairsWhoseCrossProductsPassSixtyFourBits_OrdersThemByTheirRealRatio()
    {
        // 4e9 ns is a tick of four seconds. The cross products are about 1.6e19, past long.MaxValue of 9.2e18,
        // so in 64 bits these would overflow and the order would come out at random.
        var slower = new MeasuredPair(4_000_000_000, 4_000_000_001);
        var same = new MeasuredPair(4_000_000_000, 4_000_000_000);

        Assert.That(MeasuredPair.ByRatio(slower, same), Is.GreaterThan(0));
        Assert.That(MeasuredPair.ByRatio(same, slower), Is.LessThan(0));
        Assert.That(MeasuredPair.ByRatio(same, same), Is.Zero);
    }

    [TestCase(105_000_000_000_000_000L, false, TestName = "{m}(exactly at the tolerance)")]
    [TestCase(105_000_000_000_000_001L, true, TestName = "{m}(one nanosecond over it)")]
    public void IsSlowerByMoreThan_ATimeWhoseProductWithTheTolerancePassesSixtyFourBits_JudgesItExactly(
        long headNanoseconds, bool slower)
    {
        // 1e17 ns times 105 is about 1.05e19, past long.MaxValue, so in 64 bits the tolerance would wrap.
        var pair = new MeasuredPair(100_000_000_000_000_000, headNanoseconds);

        Assert.That(pair.IsSlowerByMoreThan(5), Is.EqualTo(slower));
    }

    [Test]
    public void Ratio_APairOfMeasuredMedians_IsTheNewTimeOverTheOldOne()
    {
        var pair = new MeasuredPair(57_500, 69_000);

        Assert.That(pair.Ratio, Is.EqualTo(1.2).Within(1e-12));
    }
}
