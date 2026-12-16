// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class AllocationTests
{
    private const int WarmUpRuns = 1_000;
    private const int MeasuredRuns = 100_000;

    // The bits of every result are folded together so the call cannot be optimized away.
    private long _fold;

    /// <summary>
    /// A tick that prices, decays or compounds anything calls these thousands of times, so a single byte on
    /// the heap per call would be a collection a few ticks later, and a collection is a hitch.
    /// </summary>
    [Test]
    public void Exp_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(FMath.Exp(Arguments.ForExponential(run))));

        AssertNothingAllocated(allocated);
    }

    [Test]
    public void Log_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(FMath.Log(Arguments.ForLogarithm(run))));

        AssertNothingAllocated(allocated);
    }

    [Test]
    public void Log10_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(FMath.Log10(Arguments.ForLogarithm(run))));

        AssertNothingAllocated(allocated);
    }

    [Test]
    public void Pow_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(APower(run)));

        AssertNothingAllocated(allocated);
    }

    /// <summary>The power of pair number <paramref name="run"/>, which the pair itself must not allocate.</summary>
    private static double APower(long run)
    {
        var (theBase, exponent) = Arguments.ForPower(run);

        return FMath.Pow(theBase, exponent);
    }

    private void Fold(double result) => _fold ^= BitConverter.DoubleToInt64Bits(result);

    private void AssertNothingAllocated(long allocated) =>
        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // The runs really happened: the results of a hundred thousand arguments cannot fold to nothing.
            Assert.That(_fold, Is.Not.Zero);
        });
}
