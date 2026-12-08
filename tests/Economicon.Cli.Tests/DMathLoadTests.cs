// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>dmath</c> scenario's tick: 25,000 calls each of <c>Sqrt</c>, <c>Exp</c>, <c>Log</c> and <c>Pow</c>,
/// and the sum of result bits they leave behind.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class DMathLoadTests
{
    // The sum one tick of each number leaves, recorded from a run of the loop and the same on every machine:
    // the four functions are integer arithmetic throughout, so these are the bits every OS and CPU must
    // reach. A first record with the wrong number fails everywhere alike, which is the right failure
    // (work/m1-fixed-math/progress.md, T5).
    private const long SumOfTheFirstTick = -3_658_404_585_180_065_870;
    private const long SumOfTheFirstTwoTicks = -7_371_211_474_785_091_906;

    // Enough runs that a byte allocated once a tick shows, and few enough that a Debug build's tick - a
    // hundred thousand calls with nothing inlined - keeps the test inside the fast tier's second.
    private const int WarmUpTicks = 1;
    private const int MeasuredTicks = 2;

    [Test]
    public void RunTick_OneTick_AccumulatesTheResultBitsOfItsOwnHundredThousandCalls()
    {
        var load = new DMathLoad();

        load.RunTick(tick: 0);

        Assert.That(load.Accumulated, Is.EqualTo(SumOfTheFirstTick));
    }

    [Test]
    public void RunTick_ASecondTick_AddsTheResultsOfThatTickAndNotTheFirstsAgain()
    {
        var load = new DMathLoad();

        load.RunTick(tick: 0);
        load.RunTick(tick: 1);

        // A tick whose arguments did not come from its own number would double the first tick's sum.
        Assert.That(load.Accumulated, Is.EqualTo(SumOfTheFirstTwoTicks));
        Assert.That(load.Accumulated, Is.Not.EqualTo(2 * SumOfTheFirstTick));
    }

    [Test]
    public void Accumulated_BeforeAnyTick_IsZero()
    {
        var load = new DMathLoad();

        Assert.That(load.Accumulated, Is.Zero);
    }

    [Test]
    public void RunTick_AfterWarmUp_AllocatesNothing()
    {
        var load = new DMathLoad();

        // The tick runs on this thread alone, so this thread's count is every byte it allocated.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => load.RunTick(tick));

        Assert.That(allocated, Is.Zero);

        // The sum of all three ticks: proof the measured loop really ran and was not elided.
        Assert.That(load.Accumulated, Is.Not.Zero);
    }
}
