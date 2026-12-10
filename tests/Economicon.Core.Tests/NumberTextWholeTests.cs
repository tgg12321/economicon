// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// Reading the decimal text a content file holds into a whole number: counts and money are
/// <see cref="long"/>s, so the whole range of one must read back. The texts a whole-number field refuses are
/// in <see cref="NumberTextRefusalTests"/> with every other refusal.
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
}
