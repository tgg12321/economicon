// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>dmath</c> scenario's tick: calls to <c>Sqrt</c>, <c>Exp</c>, <c>Log</c> and <c>Pow</c>, and the sum
/// of result bits they leave behind.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class DMathLoadTests
{
    // The tick these tests run. Which arguments the loop draws, and so the sum the four functions leave, is
    // the same shape at any size, so a thousand calls each prove it and a Debug build's tick costs under a
    // millisecond. At the scenario's own 25,000 each this fixture took 1.2 s on a GitHub runner and failed
    // the fast tier's second (work/m1-fixed-math/progress.md, T20); the 25,000 itself is pinned by
    // EngineSuiteTests and run below in the slow tier.
    private const int Calls = 1_000;

    // The sum one tick of each number leaves at Calls calls each, and the same at the scenario's own 25,000,
    // recorded from a run of the loop and the same on every machine: the four functions are integer
    // arithmetic throughout, so these are the bits every OS and CPU must reach. A first record with the
    // wrong number fails everywhere alike, which is the right failure (work/m1-fixed-math/progress.md, T5).
    private const long SumOfTheFirstTick = 1_300_674_383_097_831_180;
    private const long SumOfTheFirstTwoTicks = 2_566_597_586_545_396_631;
    private const long ScenarioSumOfTheFirstTick = -3_658_404_585_180_065_870;
    private const long ScenarioSumOfTheFirstTwoTicks = -7_371_211_474_785_091_906;

    // Enough runs that a byte allocated once a tick shows, and few enough to stay well inside the second.
    private const int WarmUpTicks = 1;
    private const int MeasuredTicks = 2;

    [Test]
    public void RunTick_OneTick_AccumulatesTheResultBitsOfItsOwnCalls()
    {
        var load = new DMathLoad(Calls);

        load.RunTick(tick: 0);

        Assert.That(load.Accumulated, Is.EqualTo(SumOfTheFirstTick));
    }

    [Test]
    public void RunTick_ASecondTick_AddsTheResultsOfThatTickAndNotTheFirstsAgain()
    {
        var load = new DMathLoad(Calls);

        load.RunTick(tick: 0);
        load.RunTick(tick: 1);

        // A tick whose arguments did not come from its own number would double the first tick's sum.
        Assert.That(load.Accumulated, Is.EqualTo(SumOfTheFirstTwoTicks));
        Assert.That(load.Accumulated, Is.Not.EqualTo(2 * SumOfTheFirstTick));
    }

    [Test]
    public void Accumulated_BeforeAnyTick_IsZero()
    {
        var load = new DMathLoad(Calls);

        Assert.That(load.Accumulated, Is.Zero);
    }

    // The scenario's own size, which the parameterless constructor is for: the calls the benchmark really
    // makes, and the bits CI compares across the three machines.
    [Test]
    [Category("Slow")]
    public void RunTick_AtTheScenariosOwnSize_AccumulatesTheResultBitsOfEachTicksOwnCalls()
    {
        var load = new DMathLoad();

        load.RunTick(tick: 0);
        Assert.That(load.Accumulated, Is.EqualTo(ScenarioSumOfTheFirstTick));

        load.RunTick(tick: 1);
        Assert.That(load.Accumulated, Is.EqualTo(ScenarioSumOfTheFirstTwoTicks));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_ATickOfNoCalls_ThrowsNamingTheCallsATickMakes(int calls)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => new DMathLoad(calls));

        Assert.That(thrown.ParamName, Is.EqualTo("callsPerFunctionPerTick"));
    }

    [Test]
    public void RunTick_AfterWarmUp_AllocatesNothing()
    {
        var load = new DMathLoad(Calls);

        // The tick runs on this thread alone, so this thread's count is every byte it allocated.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => load.RunTick(tick));

        Assert.That(allocated, Is.Zero);

        // The sum of all three ticks: proof the measured loop really ran and was not elided.
        Assert.That(load.Accumulated, Is.Not.Zero);
    }
}
