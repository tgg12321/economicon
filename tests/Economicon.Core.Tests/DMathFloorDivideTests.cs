// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using NUnit.Framework.Constraints;

namespace Economicon.Core.Tests;

/// <summary>
/// Division that rounds the quotient down, towards minus infinity, as Python 3's and Lua 5.3's <c>//</c> do:
/// on two longs a long, on two <see cref="Fixed64"/> values the whole number at or below their exact quotient,
/// as a <see cref="Fixed64"/>.
/// </summary>
public class DMathFloorDivideTests
{
    private const long RawOne = 1L << 32;

    // Python's own examples (the standard types' numeric operations, note 1) and the owner's, in every sign.
    [TestCase(7L, 2L, 3L)]
    [TestCase(-7L, 2L, -4L)]
    [TestCase(7L, -2L, -4L)]
    [TestCase(-7L, -2L, 3L)]
    [TestCase(1L, 2L, 0L)]
    [TestCase(-1L, 2L, -1L)]
    [TestCase(1L, -2L, -1L)]
    [TestCase(-1L, -2L, 0L)]
    [TestCase(6L, 3L, 2L)]
    [TestCase(-6L, 3L, -2L)]
    [TestCase(long.MinValue, 1L, long.MinValue)]
    [TestCase(long.MaxValue, -1L, -long.MaxValue)]
    [TestCase(long.MinValue, long.MaxValue, -2L)]
    public void FloorDivide_TwoLongs_IsTheQuotientRoundedDown(long left, long right, long expected) =>
        Assert.That(DMath.FloorDivide(left, right), Is.EqualTo(expected));

    [Test]
    public void FloorDivide_ALongByZero_ThrowsNamingFloorDivide() =>
        Assert.That(
            () => DMath.FloorDivide(7L, 0L),
            Throws.TypeOf<DivideByZeroException>().With.Message.EqualTo(
                "DMath FloorDivide of long: the divisor is zero."));

    // The one quotient of two longs that no long holds: 2⁶³.
    [Test]
    public void FloorDivide_TheLowestLongByMinusOne_ThrowsNamingFloorDivide() =>
        Assert.That(
            () => DMath.FloorDivide(long.MinValue, -1L),
            Throws.TypeOf<OverflowException>().With.Message.EqualTo(
                "DMath FloorDivide of long overflowed: the quotient is outside the range a long holds."));

    // The floor of the exact quotient, never of the rounded one: 768 less one step, over 256, is 3 less
    // 2⁻⁴⁰, which the nearest-step divide rounds up to 3.0, and whose floor is 2.0.
    [TestCase(7 * RawOne, 2 * RawOne, 3 * RawOne)]
    [TestCase(-7 * RawOne, 2 * RawOne, -4 * RawOne)]
    [TestCase(7 * RawOne, -2 * RawOne, -4 * RawOne)]
    [TestCase(-7 * RawOne, -2 * RawOne, 3 * RawOne)]
    [TestCase((7 * RawOne) + (RawOne / 2), RawOne / 2, 15 * RawOne)]
    [TestCase((3 * RawOne) - 1, RawOne, 2 * RawOne)]
    [TestCase((3L << 40) - 1, 1L << 40, 2 * RawOne)]
    [TestCase(-1L, RawOne, -RawOne)]
    [TestCase(1L, long.MaxValue, 0L)]
    public void FloorDivide_TwoFixed64Values_IsTheWholeNumberAtOrBelowTheirExactQuotient(
        long leftRaw, long rightRaw, long expectedRaw) =>
        Assert.That(DMath.FloorDivide(Fixed64.FromRaw(leftRaw), Fixed64.FromRaw(rightRaw)).Raw, Is.EqualTo(expectedRaw));

    [Test]
    public void FloorDivide_AFixed64ByZero_ThrowsNamingFloorDivide() =>
        Assert.That(
            () => DMath.FloorDivide(Fixed64.One, Fixed64.Zero),
            Throws.TypeOf<DivideByZeroException>().With.Message.EqualTo(
                "DMath FloorDivide of Fixed64: the divisor is zero."));

    // Every pair of the reference set against an Int128 that holds every such quotient exactly.
    [TestCaseSource(typeof(Fixed64Reference), nameof(Fixed64Reference.RawPairsWithNonZeroRight))]
    public void FloorDivide_TwoLongs_IsTheExactFloorOrThrowsNamingFloorDivide(long left, long right) =>
        Assert.That(() => DMath.FloorDivide(left, right), TheResultOf(Floor(left, right), long.MinValue, long.MaxValue, "long", 0));

    // The whole quotient becomes a Fixed64 again, so it fits only when it is a whole number Q32.32 holds.
    [TestCaseSource(typeof(Fixed64Reference), nameof(Fixed64Reference.RawPairsWithNonZeroRight))]
    public void FloorDivide_TwoFixed64Values_IsTheExactFloorOrThrowsNamingFloorDivide(long leftRaw, long rightRaw) =>
        Assert.That(
            () => DMath.FloorDivide(Fixed64.FromRaw(leftRaw), Fixed64.FromRaw(rightRaw)).Raw,
            TheResultOf(Floor(leftRaw, rightRaw), int.MinValue, int.MaxValue, "Fixed64", 32));

    // Written as truncate-then-step-down over Int128, not as the sign test DMath uses.
    private static Int128 Floor(long left, long right)
    {
        var (quotient, remainder) = Int128.DivRem(left, right);
        return remainder != 0 && (remainder < 0) != (right < 0) ? quotient - 1 : quotient;
    }

    private static IResolveConstraint TheResultOf(Int128 floor, long lowest, long highest, string type, int shift) =>
        floor >= lowest && floor <= highest
            ? Is.EqualTo((long)floor << shift)
            : Throws.TypeOf<OverflowException>().With.Message.EqualTo(
                $"DMath FloorDivide of {type} overflowed: the quotient is outside the range a {type} holds.");
}
