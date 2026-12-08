// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class Fixed64ConversionTests
{
    // Every int is a whole number a Fixed64 holds, so the conversion in from int cannot fail.
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(-1)]
    [TestCase(1_000_000)]
    [TestCase(int.MaxValue)]
    [TestCase(int.MinValue)]
    public void ConversionFromInt_AnyInt_IsThatWholeNumberExactly(int value)
    {
        Fixed64 converted = value;

        Assert.That(converted.Raw, Is.EqualTo((long)value << 32));
    }

    [TestCase(0L)]
    [TestCase(1L)]
    [TestCase(-1L)]
    [TestCase(int.MaxValue)]
    [TestCase(int.MinValue)]
    public void ConversionFromLong_AWholeNumberInsideTheRange_IsThatWholeNumberExactly(long value)
    {
        var converted = (Fixed64)value;

        Assert.That(converted.Raw, Is.EqualTo(value << 32));
    }

    [TestCase(int.MaxValue + 1L)]
    [TestCase(int.MinValue - 1L)]
    [TestCase(long.MaxValue)]
    [TestCase(long.MinValue)]
    public void ConversionFromLong_AWholeNumberOutsideTheRange_ThrowsNamingTheConversion(long value)
    {
        Assert.That(
            () => (Fixed64)value,
            Throws.TypeOf<OverflowException>().With.Message.StartsWith(
                $"Fixed64 conversion from long overflowed: {value} is outside"));
    }
}
