// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>fixed-math</c> scenario's tick: overflow-checked <see cref="Fixed64"/> multiply-and-adds, and the
/// sum they leave behind.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class FixedMathLoadTests
{
    // The tick these tests run. The loop's shape - what it allocates, which pairs it draws and how each
    // product rounds - is the same at any size, so a thousand products prove it and a Debug build's tick
    // costs under a millisecond. At the scenario's own million a tick this fixture took 1.2 s on a GitHub
    // runner and failed the fast tier's second (work/m1-fixed-math/progress.md, T20); the million itself is
    // pinned by EngineSuiteTests and run below in the slow tier.
    private const int Products = 1_000;

    // The sum one tick of each number leaves at Products products, and the same at the scenario's own
    // million. All four were computed by a Q32.32 mirror written from Fixed64's rules rather than read off
    // this loop (work/m1-fixed-math/progress.md, T20), and are the same on every machine: Fixed64 is integer
    // arithmetic throughout, so these are the bits every OS and CPU must reach.
    private const long SumOfTheFirstTick = 12_529_956_206_331;
    private const long SumOfTheFirstTwoTicks = 27_974_595_675_332;
    private const long ScenarioSumOfTheFirstTick = 14_751_858_847_584;
    private const long ScenarioSumOfTheFirstTwoTicks = 134_078_033_894_251;

    // Enough runs that a byte allocated once a tick shows, and few enough to stay well inside the second.
    private const int WarmUpTicks = 1;
    private const int MeasuredTicks = 2;

    [Test]
    public void RunTick_OneTick_AccumulatesTheProductsOfItsOwnPairs()
    {
        var load = new FixedMathLoad(Products);

        load.RunTick(tick: 0);

        Assert.That(load.Accumulated.Raw, Is.EqualTo(SumOfTheFirstTick));
    }

    [Test]
    public void RunTick_ASecondTick_AddsThePairsOfThatTickAndNotTheFirstsAgain()
    {
        var load = new FixedMathLoad(Products);

        load.RunTick(tick: 0);
        load.RunTick(tick: 1);

        // A tick whose pairs did not come from its own number would double the first tick's sum.
        Assert.That(load.Accumulated.Raw, Is.EqualTo(SumOfTheFirstTwoTicks));
        Assert.That(load.Accumulated.Raw, Is.Not.EqualTo(2 * SumOfTheFirstTick));
    }

    // The scenario's own size, which the parameterless constructor is for: the numbers the benchmark really
    // multiplies, and the ones CI compares across the three machines.
    [Test]
    [Category("Slow")]
    public void RunTick_AtTheScenariosOwnSize_AccumulatesTheMillionProductsOfEachTicksOwnPairs()
    {
        var load = new FixedMathLoad();

        load.RunTick(tick: 0);
        Assert.That(load.Accumulated.Raw, Is.EqualTo(ScenarioSumOfTheFirstTick));

        load.RunTick(tick: 1);
        Assert.That(load.Accumulated.Raw, Is.EqualTo(ScenarioSumOfTheFirstTwoTicks));
    }

    [Test]
    public void Accumulated_BeforeAnyTick_IsZero()
    {
        var load = new FixedMathLoad(Products);

        Assert.That(load.Accumulated.Raw, Is.Zero);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_ATickOfNoProducts_ThrowsNamingTheProductsATickDoes(int products)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => new FixedMathLoad(products));

        Assert.That(thrown.ParamName, Is.EqualTo("productsPerTick"));
    }

    [Test]
    public void RunTick_AfterWarmUp_AllocatesNothing()
    {
        var load = new FixedMathLoad(Products);

        // The tick runs on this thread alone, so this thread's count is every byte it allocated.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => load.RunTick(tick));

        Assert.That(allocated, Is.Zero);

        // The sum of all three ticks: proof the measured loop really ran and was not elided.
        Assert.That(load.Accumulated.Raw, Is.Not.Zero);
    }
}
