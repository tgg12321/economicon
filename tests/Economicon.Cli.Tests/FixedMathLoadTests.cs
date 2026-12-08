// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>fixed-math</c> scenario's tick: a million overflow-checked <see cref="Fixed64"/> multiply-and-adds,
/// and the sum they leave behind.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class FixedMathLoadTests
{
    // The sum one tick of each number leaves, recorded from a run of the loop and the same on every machine:
    // Fixed64 is integer arithmetic throughout, so these are the bits every OS and CPU must reach. A first
    // record with the wrong number fails everywhere alike, which is the right failure
    // (work/m1-fixed-math/progress.md, T5).
    private const long SumOfTheFirstTick = 14_751_858_847_584;
    private const long SumOfTheFirstTwoTicks = 134_078_033_894_251;

    // Enough runs that a byte allocated once a tick shows, and few enough that a Debug build's tick - a
    // million products with nothing inlined - keeps the test inside the fast tier's second.
    private const int WarmUpTicks = 1;
    private const int MeasuredTicks = 2;

    [Test]
    public void RunTick_OneTick_AccumulatesTheMillionProductsOfItsOwnPairs()
    {
        var load = new FixedMathLoad();

        load.RunTick(tick: 0);

        Assert.That(load.Accumulated.Raw, Is.EqualTo(SumOfTheFirstTick));
    }

    [Test]
    public void RunTick_ASecondTick_AddsThePairsOfThatTickAndNotTheFirstsAgain()
    {
        var load = new FixedMathLoad();

        load.RunTick(tick: 0);
        load.RunTick(tick: 1);

        // A tick whose pairs did not come from its own number would double the first tick's sum.
        Assert.That(load.Accumulated.Raw, Is.EqualTo(SumOfTheFirstTwoTicks));
        Assert.That(load.Accumulated.Raw, Is.Not.EqualTo(2 * SumOfTheFirstTick));
    }

    [Test]
    public void Accumulated_BeforeAnyTick_IsZero()
    {
        var load = new FixedMathLoad();

        Assert.That(load.Accumulated.Raw, Is.Zero);
    }

    [Test]
    public void RunTick_AfterWarmUp_AllocatesNothing()
    {
        var load = new FixedMathLoad();

        // The tick runs on this thread alone, so this thread's count is every byte it allocated.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => load.RunTick(tick));

        Assert.That(allocated, Is.Zero);

        // The sum of all three ticks: proof the measured loop really ran and was not elided.
        Assert.That(load.Accumulated.Raw, Is.Not.Zero);
    }
}
