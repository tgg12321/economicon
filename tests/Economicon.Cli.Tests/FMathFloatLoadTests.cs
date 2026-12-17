// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The load behind the decimal-math-float scenario: the same arguments every tick, a fold of every result's
/// bits, and a time of its own for each of the seven single-precision functions.
/// </summary>
// The allocation test below reads the bytes of a tick, which is exact only where no other fixture runs beside
// it (Allocation.Measure).
[NonParallelizable]
public class FMathFloatLoadTests
{
    // A thousandth of the scenario's own size: the arguments are drawn in the same order at any size, so a
    // fast test can pin the fold of a tick of them.
    private const int Calls = 1_000;
    private const int WarmUpTicks = 1;
    private const int MeasuredTicks = 2;

    // The fold of one tick of 1,000 calls each, recorded from a run. It is the same on every machine: every
    // argument is drawn by this library's own exponential and logarithm from a fixed seed, and every function
    // it is handed to answers the same bits everywhere.
    private const long FoldOfTheFirstTick = 5_134_070_933_381;

    // The fake clock steps a microsecond on every reading, so each function reads as a microsecond on each of
    // the two measured ticks.
    private static readonly long[] AMicrosecondOnEachMeasuredTick = [1, 1];

    private static readonly string[] TheSevenFunctions =
    [
        "engine:exp", "engine:log", "engine:log10", "engine:pow", "engine:sin", "engine:cos", "engine:acos",
    ];

    [Test]
    public void RunTick_AFirstTick_FoldsTheBitsOfEveryResult()
    {
        var load = LoadOfATinyPass();

        load.RunTick(0);

        Assert.That(load.Accumulated, Is.EqualTo(FoldOfTheFirstTick));
    }

    [Test]
    public void FunctionTimes_AfterTheMeasuredTicks_HoldEachFunctionsOwnTimes()
    {
        var load = LoadOfATinyPass();

        load.RunTick(0);
        load.RunTick(1);
        load.RunTick(2);

        var times = load.FunctionTimes();

        Assert.That(times.Select(function => function.Id), Is.EqualTo(TheSevenFunctions));

        // The width a function was called at is what tells these times from the double load's, which carry
        // the same names.
        Assert.That(times.Select(function => function.Phase), Is.All.EqualTo("float"));
        Assert.That(times[0].Timestamps.ToArray(), Is.EqualTo(AMicrosecondOnEachMeasuredTick));
        Assert.That(times[^1].Timestamps.ToArray(), Is.EqualTo(AMicrosecondOnEachMeasuredTick));
    }

    [Test]
    public void RunTick_PastTheLastMeasuredTick_FailsNamingTheTick()
    {
        var load = LoadOfATinyPass();

        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => load.RunTick(WarmUpTicks + MeasuredTicks));

        Assert.That(thrown.ParamName, Is.EqualTo("tick"));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_ATickOfNoCalls_ThrowsNamingTheCallsATickMakes(int calls)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(
            () => new FMathFloatLoad(new FakeClock(DateTimeOffset.UnixEpoch), WarmUpTicks, MeasuredTicks, calls));

        Assert.That(thrown.ParamName, Is.EqualTo("callsPerFunctionPerTick"));
    }

    [Test]
    public void RunTick_AfterWarmUp_AllocatesNothing()
    {
        var load = LoadOfATinyPass();

        var bytes = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => load.RunTick(tick));

        Assert.That(bytes, Is.Zero);
        Assert.That(load.Accumulated, Is.Not.Zero);
    }

    private static FMathFloatLoad LoadOfATinyPass() =>
        new(new FakeClock(DateTimeOffset.UnixEpoch), WarmUpTicks, MeasuredTicks, Calls);
}
