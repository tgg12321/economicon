// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The square root of a <see cref="Fixed64"/>: exact where the result is a step of the format, and the
/// nearest step otherwise. The whole accepted range is checked against the reference in
/// the accuracy fixture; these are the cases a reader can check by hand.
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
}
