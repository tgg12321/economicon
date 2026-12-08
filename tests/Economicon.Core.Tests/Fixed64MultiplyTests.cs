// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class Fixed64MultiplyTests
{
    // A price times a count, a rate times an amount: the products the engine does all day, where the result
    // needs no rounding at all.
    [TestCase(2, 3, 6)]
    [TestCase(-2, 3, -6)]
    [TestCase(-2, -3, 6)]
    [TestCase(1, 0, 0)]
    public void Multiply_TwoWholeNumbers_IsTheirExactProduct(int left, int right, int expected)
    {
        Assert.That(((Fixed64)left * right).Raw, Is.EqualTo(((Fixed64)expected).Raw));
    }

    [Test]
    public void Multiply_AHalfByAWholeNumber_IsTheExactHalfOfIt()
    {
        var half = Fixed64.FromRaw(1L << 31);

        Assert.That((half * 6).Raw, Is.EqualTo(((Fixed64)3).Raw));
    }
}
