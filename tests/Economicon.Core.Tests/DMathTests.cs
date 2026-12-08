// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The exact <see cref="DMath"/> functions: the ones that pick a value rather than compute one, so they carry
/// no error bound and only their edges can go wrong.
/// </summary>
public class DMathTests
{
    // 2^32 steps to the whole number, so a raw value of this is one.
    private const long RawOne = 1L << 32;

    [TestCase(0L, 0L)]
    [TestCase(1L, 1L)]
    [TestCase(-1L, 1L)]
    [TestCase(RawOne, RawOne)]
    [TestCase(-RawOne, RawOne)]
    [TestCase(long.MaxValue, long.MaxValue)]
    [TestCase(long.MinValue + 1, long.MaxValue)]
    public void Abs_OfALong_IsItsDistanceFromZero(long value, long expected) =>
        Assert.That(DMath.Abs(value), Is.EqualTo(expected));

    [TestCase(0L, 0L)]
    [TestCase(1L, 1L)]
    [TestCase(-1L, 1L)]
    [TestCase(RawOne, RawOne)]
    [TestCase(-RawOne, RawOne)]
    [TestCase(long.MaxValue, long.MaxValue)]
    [TestCase(long.MinValue + 1, long.MaxValue)]
    public void Abs_OfAFixed64_IsItsDistanceFromZero(long raw, long expectedRaw) =>
        Assert.That(DMath.Abs(Fixed64.FromRaw(raw)).Raw, Is.EqualTo(expectedRaw));

    // The one value in either type whose distance from zero the type cannot hold: two's complement keeps one
    // more negative value than positive. The whole message is asserted because an overflow inside a sim tick
    // has to say which function could not hold its result.
    [Test]
    public void Abs_OfTheLowestLong_ThrowsNamingAbsOfLong() =>
        Assert.That(
            () => DMath.Abs(long.MinValue),
            Throws.TypeOf<OverflowException>().With.Message.EqualTo(
                "DMath Abs of long overflowed: the lowest value's distance from zero is outside the range a "
                + "long holds."));

    [Test]
    public void Abs_OfTheLowestFixed64_ThrowsNamingAbsOfFixed64() =>
        Assert.That(
            () => DMath.Abs(Fixed64.MinValue),
            Throws.TypeOf<OverflowException>().With.Message.EqualTo(
                "DMath Abs of Fixed64 overflowed: the lowest value's distance from zero is outside the range a "
                + "Fixed64 holds."));

    [TestCase(long.MinValue, -1)]
    [TestCase(-RawOne, -1)]
    [TestCase(-1L, -1)]
    [TestCase(0L, 0)]
    [TestCase(1L, 1)]
    [TestCase(RawOne, 1)]
    [TestCase(long.MaxValue, 1)]
    public void Sign_OfALong_IsMinusOneZeroOrOne(long value, int expected) =>
        Assert.That(DMath.Sign(value), Is.EqualTo(expected));

    [TestCase(long.MinValue, -1)]
    [TestCase(-RawOne, -1)]
    [TestCase(-1L, -1)]
    [TestCase(0L, 0)]
    [TestCase(1L, 1)]
    [TestCase(RawOne, 1)]
    [TestCase(long.MaxValue, 1)]
    public void Sign_OfAFixed64_IsMinusOneZeroOrOne(long raw, int expected) =>
        Assert.That(DMath.Sign(Fixed64.FromRaw(raw)), Is.EqualTo(expected));

    [TestCase(1L, 2L, 1L)]
    [TestCase(2L, 1L, 1L)]
    [TestCase(-1L, 1L, -1L)]
    [TestCase(0L, 3L, 0L)]
    [TestCase(-3L, 0L, -3L)]
    [TestCase(7L, 7L, 7L)]
    [TestCase(long.MinValue, long.MaxValue, long.MinValue)]
    [TestCase(long.MaxValue, long.MinValue, long.MinValue)]
    public void Min_OfTwoLongs_IsTheLowerOne(long left, long right, long expected) =>
        Assert.That(DMath.Min(left, right), Is.EqualTo(expected));

    [TestCase(1L, 2L, 2L)]
    [TestCase(2L, 1L, 2L)]
    [TestCase(-1L, 1L, 1L)]
    [TestCase(0L, 3L, 3L)]
    [TestCase(-3L, 0L, 0L)]
    [TestCase(7L, 7L, 7L)]
    [TestCase(long.MinValue, long.MaxValue, long.MaxValue)]
    [TestCase(long.MaxValue, long.MinValue, long.MaxValue)]
    public void Max_OfTwoLongs_IsTheHigherOne(long left, long right, long expected) =>
        Assert.That(DMath.Max(left, right), Is.EqualTo(expected));

    [TestCase(1L, 2L, 1L)]
    [TestCase(2L, 1L, 1L)]
    [TestCase(-RawOne, RawOne, -RawOne)]
    [TestCase(0L, RawOne, 0L)]
    [TestCase(-RawOne, 0L, -RawOne)]
    [TestCase(RawOne, RawOne, RawOne)]
    [TestCase(long.MinValue, long.MaxValue, long.MinValue)]
    [TestCase(long.MaxValue, long.MinValue, long.MinValue)]
    public void Min_OfTwoFixed64Values_IsTheLowerOne(long leftRaw, long rightRaw, long expectedRaw) =>
        Assert.That(
            DMath.Min(Fixed64.FromRaw(leftRaw), Fixed64.FromRaw(rightRaw)).Raw, Is.EqualTo(expectedRaw));

    [TestCase(1L, 2L, 2L)]
    [TestCase(2L, 1L, 2L)]
    [TestCase(-RawOne, RawOne, RawOne)]
    [TestCase(0L, RawOne, RawOne)]
    [TestCase(-RawOne, 0L, 0L)]
    [TestCase(RawOne, RawOne, RawOne)]
    [TestCase(long.MinValue, long.MaxValue, long.MaxValue)]
    [TestCase(long.MaxValue, long.MinValue, long.MaxValue)]
    public void Max_OfTwoFixed64Values_IsTheHigherOne(long leftRaw, long rightRaw, long expectedRaw) =>
        Assert.That(
            DMath.Max(Fixed64.FromRaw(leftRaw), Fixed64.FromRaw(rightRaw)).Raw, Is.EqualTo(expectedRaw));

    // Below the minimum, inside, above the maximum, on each bound, bounds that meet, and the whole range.
    [TestCase(-5L, 0L, 10L, 0L)]
    [TestCase(5L, 0L, 10L, 5L)]
    [TestCase(15L, 0L, 10L, 10L)]
    [TestCase(0L, 0L, 10L, 0L)]
    [TestCase(10L, 0L, 10L, 10L)]
    [TestCase(5L, 7L, 7L, 7L)]
    [TestCase(long.MinValue, long.MinValue, long.MaxValue, long.MinValue)]
    [TestCase(long.MaxValue, long.MinValue, long.MaxValue, long.MaxValue)]
    [TestCase(long.MinValue, long.MaxValue, long.MaxValue, long.MaxValue)]
    [TestCase(long.MaxValue, long.MinValue, long.MinValue, long.MinValue)]
    public void Clamp_OfALong_BringsItInsideTheBounds(long value, long minimum, long maximum, long expected) =>
        Assert.That(DMath.Clamp(value, minimum, maximum), Is.EqualTo(expected));

    [TestCase(-5L, 0L, 10L, 0L)]
    [TestCase(5L, 0L, 10L, 5L)]
    [TestCase(15L, 0L, 10L, 10L)]
    [TestCase(0L, 0L, 10L, 0L)]
    [TestCase(10L, 0L, 10L, 10L)]
    [TestCase(5L, 7L, 7L, 7L)]
    [TestCase(long.MinValue, long.MinValue, long.MaxValue, long.MinValue)]
    [TestCase(long.MaxValue, long.MinValue, long.MaxValue, long.MaxValue)]
    [TestCase(long.MinValue, long.MaxValue, long.MaxValue, long.MaxValue)]
    [TestCase(long.MaxValue, long.MinValue, long.MinValue, long.MinValue)]
    public void Clamp_OfAFixed64_BringsItInsideTheBounds(
        long valueRaw, long minimumRaw, long maximumRaw, long expectedRaw) =>
        Assert.That(
            DMath.Clamp(
                Fixed64.FromRaw(valueRaw), Fixed64.FromRaw(minimumRaw), Fixed64.FromRaw(maximumRaw)).Raw,
            Is.EqualTo(expectedRaw));

    // Crossed bounds have no value between them, so there is nothing to return and nothing to round to. A
    // caller that computed its own bounds has a bug, and a silent answer would hide it for a whole run.
    [Test]
    public void Clamp_OfALong_WithTheMinimumAboveTheMaximum_ThrowsNamingClampOfLong() =>
        Assert.That(
            () => DMath.Clamp(0L, 1L, 0L),
            Throws.TypeOf<ArgumentOutOfRangeException>()
                .With.Property("ParamName").EqualTo("minimum")
                .And.Message.StartsWith(
                    "DMath Clamp of long: the minimum is above the maximum, so no value lies between them."));

    [Test]
    public void Clamp_OfAFixed64_WithTheMinimumAboveTheMaximum_ThrowsNamingClampOfFixed64() =>
        Assert.That(
            () => DMath.Clamp(Fixed64.Zero, Fixed64.Epsilon, Fixed64.Zero),
            Throws.TypeOf<ArgumentOutOfRangeException>()
                .With.Property("ParamName").EqualTo("minimum")
                .And.Message.StartsWith(
                    "DMath Clamp of Fixed64: the minimum is above the maximum, so no value lies between them."));

    // The bounds are crossed by one step at the far ends too, where a check written on a difference rather
    // than a comparison would overflow and let the call through.
    [Test]
    public void Clamp_WithTheBoundsTheWholeRangeApart_ThrowsRatherThanOverflowingItsOwnCheck() =>
        Assert.Multiple(() =>
        {
            Assert.That(
                () => DMath.Clamp(0L, long.MinValue + 1, long.MinValue),
                Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(
                () => DMath.Clamp(0L, long.MaxValue, long.MaxValue - 1),
                Throws.TypeOf<ArgumentOutOfRangeException>());
        });
}
