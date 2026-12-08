// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The square root of a <see cref="Fixed64"/>: exact where the true root is a step of the format, and the
/// nearest step otherwise. The whole accepted range is checked against the reference in the accuracy fixture;
/// these are the cases a reader can check by hand.
/// </summary>
public class DMathSqrtTests
{
    // 2^32 steps to the whole number, so a raw value of this is one.
    private const long RawOne = 1L << 32;

    // The largest whole number whose square a Fixed64 holds: 46,341² is above 2³¹ and would not fit.
    private const long LargestWholeRoot = 46_340;

    [TestCase(0L, 0L)]
    [TestCase(RawOne, RawOne)]
    [TestCase(4 * RawOne, 2 * RawOne)]
    [TestCase(9 * RawOne, 3 * RawOne)]
    [TestCase(LargestWholeRoot * LargestWholeRoot * RawOne, LargestWholeRoot * RawOne)]
    public void Sqrt_OfASquareOfAWholeNumber_IsThatWholeNumberExactly(long raw, long expected) =>
        Assert.That(DMath.Sqrt(Fixed64.FromRaw(raw)), Is.EqualTo(Fixed64.FromRaw(expected)));

    // A root of a power of four whose exponent is even lands on a step as well, which reaches the two ends of
    // the range: the smallest step's root is 2⁻¹⁶, and 2³⁰'s is 2¹⁵.
    [TestCase(1L, 1L << 16)]
    [TestCase(1L << 62, 1L << 47)]
    public void Sqrt_OfAnEvenPowerOfTwo_IsHalfThatPowerExactly(long raw, long expected) =>
        Assert.That(DMath.Sqrt(Fixed64.FromRaw(raw)), Is.EqualTo(Fixed64.FromRaw(expected)));

    // Values whose root is irrational, so the result is the nearest step and the rounding is what is being
    // read. The expected raws come from the integer square root of raw·2³² taken in Python with exact
    // integers, which is the same quantity the reference computes and a different implementation of it.
    //
    // A half's root is 0.70710678...: its floor is 3,037,000,499 steps and the remainder clears the midway
    // point, so the nearest step is the one above. Two and three are the same shape; 46,341 is the first
    // whole number whose square a Fixed64 cannot hold, so its root is reached from the value below it.
    [TestCase(1L << 31, 3_037_000_500L)]
    [TestCase(2 * RawOne, 6_074_001_000L)]
    [TestCase(3 * RawOne, 7_439_101_574L)]
    [TestCase(2L, 92_682L)]
    public void Sqrt_OfAValueWhoseRootIsNotAStep_IsTheNearestStep(long raw, long expected) =>
        Assert.That(DMath.Sqrt(Fixed64.FromRaw(raw)), Is.EqualTo(Fixed64.FromRaw(expected)));

    // The far side of the rounding, as near the midway point as a root ever gets from below: for both of
    // these the part of the radicand the floor leaves over is exactly the floor itself, which is one step
    // short of what it takes to pass the midway point. A comparison written as "at least" rather than "more
    // than" would round both of them up and give a result one step too high.
    [TestCase(RawOne - 1, RawOne - 1)]
    [TestCase(RawOne + 1, RawOne)]
    public void Sqrt_OfAValueJustBelowTheMidwayPoint_IsTheStepBelow(long raw, long expected) =>
        Assert.That(DMath.Sqrt(Fixed64.FromRaw(raw)), Is.EqualTo(Fixed64.FromRaw(expected)));

    // And the near side: the tightest root above the midway point that a value around one reaches, 110 steps
    // of the radicand past it. A rounding that only triggered on a wide margin would leave this one low.
    [Test]
    public void Sqrt_OfAValueJustAboveTheMidwayPoint_IsTheStepAbove() =>
        Assert.That(
            DMath.Sqrt(Fixed64.FromRaw(4_295_894_165L)),
            Is.EqualTo(Fixed64.FromRaw(4_295_430_706L)));

    // The top of what Sqrt accepts. The largest value a Fixed64 holds is just under 2³¹, whose root is just
    // under 2¹⁵·⁵, so the result sits nowhere near the top of the range: Sqrt is the one function here that
    // can never overflow, and nothing has to be checked for it. The two highest values collapse onto one
    // root, and must: a root grows about one step for every 92,700 steps the value grows at this size (the
    // value's own root over 2¹⁵), so one step off the top of the range cannot move the root at all. Walking
    // down from the largest value, it takes 82,731 steps before the root changes.
    [TestCase(long.MaxValue, 199_032_864_766_430L)]
    [TestCase(long.MaxValue - 1, 199_032_864_766_430L)]
    [TestCase((1L << 62) - 1, 140_737_488_355_328L)]
    public void Sqrt_OfTheLargestValues_IsTheirRootAndNeverOverflows(long raw, long expected) =>
        Assert.That(DMath.Sqrt(Fixed64.FromRaw(raw)), Is.EqualTo(Fixed64.FromRaw(expected)));

    [TestCase(-1L)]
    [TestCase(-RawOne)]
    [TestCase(long.MinValue)]
    [TestCase(long.MinValue + 1)]
    public void Sqrt_OfANegativeValue_ThrowsNamingTheFunction(long raw)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(
            () => DMath.Sqrt(Fixed64.FromRaw(raw)));

        Assert.Multiple(() =>
        {
            Assert.That(thrown!.Message, Does.Contain("DMath Sqrt"));
            Assert.That(thrown.ParamName, Is.EqualTo("value"));
        });
    }
}
