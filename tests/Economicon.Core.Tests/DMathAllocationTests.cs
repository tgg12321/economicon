// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class DMathAllocationTests
{
    private const int WarmUpRuns = 1_000;
    private const int MeasuredRuns = 100_000;
    private const int LastRun = WarmUpRuns + MeasuredRuns - 1;

    private (long Abs, int Sign, long Min, long Max, long Clamp) _longResults;
    private (Fixed64 Abs, int Sign, Fixed64 Min, Fixed64 Max, Fixed64 Clamp) _fixedResults;

    // A rate clamped and compared for every entity in a tick cannot afford a byte: these functions pick one
    // of their arguments, and both a long and a Fixed64 travel by value, so nothing here touches the heap.
    [Test]
    public void TheLongFunctions_AfterWarmUp_AllocateNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, RunEveryLongFunction);

        Assert.That(allocated, Is.Zero);
        Assert.That(
            _longResults,
            Is.EqualTo((Abs: (long)LastRun, Sign: -1, Min: -LastRun, Max: (long)LastRun, Clamp: 0L)));
    }

    [Test]
    public void TheFixed64Functions_AfterWarmUp_AllocateNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, RunEveryFixed64Function);

        Assert.That(allocated, Is.Zero);
        Assert.That(
            _fixedResults,
            Is.EqualTo((
                Abs: Fixed64.FromRaw(LastRun),
                Sign: -1,
                Min: Fixed64.FromRaw(-LastRun),
                Max: Fixed64.FromRaw(LastRun),
                Clamp: Fixed64.Zero)));
    }

    private void RunEveryLongFunction(int number)
    {
        var negative = -(long)number;

        // The value is below the bounds from run 1 on, so the clamp returns the minimum it was given.
        _longResults = (
            DMath.Abs(negative),
            DMath.Sign(negative),
            DMath.Min(negative, number),
            DMath.Max(negative, number),
            DMath.Clamp(negative, 0L, number));
    }

    private void RunEveryFixed64Function(int number)
    {
        var negative = Fixed64.FromRaw(-(long)number);
        var positive = Fixed64.FromRaw(number);

        _fixedResults = (
            DMath.Abs(negative),
            DMath.Sign(negative),
            DMath.Min(negative, positive),
            DMath.Max(negative, positive),
            DMath.Clamp(negative, Fixed64.Zero, positive));
    }
}
