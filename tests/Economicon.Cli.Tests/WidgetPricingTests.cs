// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// What the stand-in mod does with the engine's exact numbers (testmods/TestMod): a price in
/// <see cref="Fixed64"/>, a <see cref="DMath"/> function and the money helpers, reached through
/// Economicon.Core's public API alone, as a mod reaches them.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class WidgetPricingTests
{
    // Enough runs that a byte allocated once a tick shows, and few enough that a Debug build's tick - ten
    // thousand priced batches - keeps the test inside the fast tier's second.
    private const int WarmUpTicks = 1;
    private const int MeasuredTicks = 2;

    // What one tick of each number earns, recorded from a run and the same on every machine: Fixed64, Sqrt
    // and the money helpers are integer arithmetic throughout (work/m1-fixed-math/progress.md, T5).
    private const long EarnedByTheFirstTick = 1_597_982_234;
    private const long EarnedByTheFirstTwoTicks = 3_196_239_381;

    [Test]
    public void PriceOf_ABatchOfFour_IsTheUnitPriceTimesTheWholeRootOfItsSize()
    {
        // 12.50 a widget times a root of exactly 2: the Fixed64 multiply is exact, so nothing is rounded here.
        Assert.That(WidgetPricing.PriceOf(4).ToString(), Is.EqualTo("25.0000000000"));
    }

    [Test]
    public void PriceOf_ABatchWhoseRootIsNotWhole_TakesTheNearestRootTheTypeHolds()
    {
        // 12.50 times the root of 2: DMath.Sqrt rounds the root to the nearest 2⁻³², and the multiply rounds
        // the product. A root computed any other way would differ in the last places printed here.
        Assert.That(WidgetPricing.PriceOf(2).ToString(), Is.EqualTo("17.6776695298"));
    }

    [TestCase(1, 12, TestName = "Sell_ABatchWorthTwelveAndAHalf_EarnsTwelve")]
    [TestCase(9, 338, TestName = "Sell_ABatchWorthThreeHundredAndThirtySevenAndAHalf_EarnsThreeHundredAndThirtyEight")]
    public void Sell_ABatchWhoseMoneyFallsExactlyHalfway_RoundsItToTheEvenMinorUnit(long widgets, long money)
    {
        var pricing = new WidgetPricing();

        // DMath.Scale rounds an exact half to the even neighbour: 12.5 down to 12, 337.5 up to 338.
        Assert.That(pricing.Sell(widgets), Is.EqualTo(money));
        Assert.That(pricing.Earned, Is.EqualTo(money));
    }

    [Test]
    public void Sell_ASecondBatch_AddsWhatItEarnedToTheTotal()
    {
        var pricing = new WidgetPricing();

        pricing.Sell(widgets: 4);
        pricing.Sell(widgets: 9);

        // 100 for the four and 338 for the nine, summed by the money helper that checks its own result.
        Assert.That(pricing.Earned, Is.EqualTo(438));
    }

    [Test]
    public void Earned_BeforeAnyBatch_IsNothing()
    {
        Assert.That(new WidgetPricing().Earned, Is.Zero);
    }

    [Test]
    public void RunTick_OneTick_EarnsTheMoneyOfItsOwnBatches()
    {
        var pricing = new WidgetPricing();

        pricing.RunTick(tick: 0);

        Assert.That(pricing.Earned, Is.EqualTo(EarnedByTheFirstTick));
    }

    [Test]
    public void RunTick_ASecondTick_PricesThatTicksBatchesAndNotTheFirstsAgain()
    {
        var pricing = new WidgetPricing();

        pricing.RunTick(tick: 0);
        pricing.RunTick(tick: 1);

        // A tick whose batches did not start from its own number would double the first tick's earnings.
        Assert.That(pricing.Earned, Is.EqualTo(EarnedByTheFirstTwoTicks));
        Assert.That(pricing.Earned, Is.Not.EqualTo(2 * EarnedByTheFirstTick));
    }

    [Test]
    public void RunTick_AfterWarmUp_AllocatesNothing()
    {
        var pricing = new WidgetPricing();

        // The tick runs on this thread alone, so this thread's count is every byte it allocated.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => pricing.RunTick(tick));

        Assert.That(allocated, Is.Zero);

        // What all three ticks earned: proof the measured loop really ran and was not elided.
        Assert.That(pricing.Earned, Is.Not.Zero);
    }
}
