// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// Reading the decimal text a content file holds into a whole number: counts and money are
/// <see cref="long"/>s, so the whole range of one must read back, and a field written with a point is a
/// mistake the modder hears about rather than a value quietly rounded.
/// </summary>
public class NumberTextWholeTests
{
    [TestCase("0", 0L)]
    [TestCase("-0", 0L)]
    [TestCase("7", 7L)]
    [TestCase("-7", -7L)]
    [TestCase("9223372036854775807", long.MaxValue)]
    [TestCase("-9223372036854775808", long.MinValue)]
    public void TryParseWhole_ADecimalText_IsThatWholeNumber(string text, long expected)
    {
        var read = NumberText.TryParseWhole(text, out var value, out var fault);

        Assert.That(read, Is.True, FormattableString.Invariant($"fault {fault}"));
        Assert.That(value, Is.EqualTo(expected));
    }

    [TestCase("9223372036854775808", TestName = "the first whole number past the range")]
    [TestCase("-9223372036854775809", TestName = "the first whole number below the range")]
    public void TryParseWhole_TextOutsideTheRange_IsOutOfRange(string text)
    {
        var read = NumberText.TryParseWhole(text, out _, out var fault);

        Assert.That(read, Is.False);
        Assert.That(fault, Is.EqualTo(NumberTextFault.OutOfRange));
    }

    // A whole-number field takes no point at all, not even one with nothing but zeros past it: a count
    // written 1.5 is a mistake in the file, and 5.0 is a modder writing a Fixed64's text in the wrong field.
    [TestCase("1.5")]
    [TestCase("5.0")]
    public void TryParseWhole_TextWithAPoint_IsAPointInAWholeNumber(string text)
    {
        var read = NumberText.TryParseWhole(text, out _, out var fault);

        Assert.That(read, Is.False);
        Assert.That(fault, Is.EqualTo(NumberTextFault.PointInAWholeNumber));
    }
}
