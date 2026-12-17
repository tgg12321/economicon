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

    [Test]
    public void Sin_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(FMath.Sin(Arguments.ForAngle(run))));

        AssertNothingAllocated(allocated);
    }

    [Test]
    public void Cos_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(FMath.Cos(Arguments.ForAngle(run))));

        AssertNothingAllocated(allocated);
    }

    [Test]
    public void Tan_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(FMath.Tan(Arguments.ForAngle(run))));

        AssertNothingAllocated(allocated);
    }

    [Test]
    public void SinCos_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(ASineAndCosine(run)));

        AssertNothingAllocated(allocated);
    }

    [Test]
    public void Asin_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(FMath.Asin(Arguments.ForUnitRange(run))));

        AssertNothingAllocated(allocated);
    }

    [Test]
    public void Acos_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(FMath.Acos(Arguments.ForUnitRange(run))));

        AssertNothingAllocated(allocated);
    }

    [Test]
    public void Atan2_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(ADirection(run)));

        AssertNothingAllocated(allocated);
    }

    /// <summary>
    /// The <c>float</c> functions widen their argument and narrow the answer, which are register moves; a
    /// byte on the heap here would mean one of them boxed something on the way.
    /// </summary>
    [Test]
    public void Exp_OfAFloatAfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(FMath.Exp(SingleArguments.ForExponential(run))));

        AssertNothingAllocated(allocated);
    }

    [Test]
    public void Log_OfAFloatAfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(FMath.Log(SingleArguments.ForLogarithm(run))));

        AssertNothingAllocated(allocated);
    }

    [Test]
    public void Log10_OfAFloatAfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(FMath.Log10(SingleArguments.ForLogarithm(run))));

        AssertNothingAllocated(allocated);
    }

    [Test]
    public void Pow_OfFloatsAfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(APowerOfSingles(run)));

        AssertNothingAllocated(allocated);
    }

    [Test]
    public void Sin_OfAFloatAfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(FMath.Sin(SingleArguments.ForAngle(run))));

        AssertNothingAllocated(allocated);
    }

    [Test]
    public void Cos_OfAFloatAfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(FMath.Cos(SingleArguments.ForAngle(run))));

        AssertNothingAllocated(allocated);
    }

    [Test]
    public void Acos_OfAFloatAfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => Fold(FMath.Acos(SingleArguments.ForUnitRange(run))));

        AssertNothingAllocated(allocated);
    }

    /// <summary>The arc tangent of pair number <paramref name="run"/>, which the pair itself must not allocate.</summary>
    private static double ADirection(long run)
    {
        var (height, breadth) = Arguments.ForDirection(run);

        return FMath.Atan2(height, breadth);
    }

    /// <summary>The power of pair number <paramref name="run"/>, which the pair itself must not allocate.</summary>
    private static double APower(long run)
    {
        var (theBase, exponent) = Arguments.ForPower(run);

        return FMath.Pow(theBase, exponent);
    }

    /// <summary>The power of float pair number <paramref name="run"/>, which the pair itself must not allocate.</summary>
    private static float APowerOfSingles(long run)
    {
        var (theBase, exponent) = SingleArguments.ForPower(run);

        return FMath.Pow(theBase, exponent);
    }

    /// <summary>Both results of angle number <paramref name="run"/>, folded so the pair cannot be dropped.</summary>
    private static double ASineAndCosine(long run)
    {
        var (sine, cosine) = FMath.SinCos(Arguments.ForAngle(run));

        return sine + cosine;
    }

    private void Fold(double result) => _fold ^= BitConverter.DoubleToInt64Bits(result);

    private void Fold(float result) => _fold ^= BitConverter.SingleToInt32Bits(result);

    private void AssertNothingAllocated(long allocated) =>
        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // The runs really happened: the results of a hundred thousand arguments cannot fold to nothing.
            Assert.That(_fold, Is.Not.Zero);
        });
}
