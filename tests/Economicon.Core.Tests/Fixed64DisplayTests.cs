// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// How a <see cref="Fixed64"/> leaves tier L: its decimal text, which is the form <c>econ</c>'s JSON
/// carries, and its two conversions out to floating point, which are for presentation and nothing else.
/// </summary>
public class Fixed64DisplayTests
{
    // 2^32 steps to the whole number, restated here rather than read from Fixed64 so the values below are
    // fixed by the test and not by the type under test.
    private const long RawOne = 1L << 32;

    // The decimal places the text carries. Ten, because the step between two values is 2^-32, about
    // 2.33e-10: nine places cannot tell neighbours apart and ten can.
    private const int DecimalPlaces = 10;

    // A value whose exact decimal expansion ends exactly halfway between two ten-place decimals: an odd
    // number of 2048ths. 1/2048 is 0.00048828125 exactly, whose eleventh place is a 5 with nothing after it.
    private const long RawOfAnExactHalfDown = 1L << 21;

    // 3/2048, 0.00146484375 exactly: the same tie, where the neighbour below is odd and the tie goes up.
    private const long RawOfAnExactHalfUp = 3L << 21;

    // Raw steps past one that sit exactly halfway between two floats. A float either side of one steps by
    // 2^-23, which is 512 raw steps, so 256 of them is a tie: it goes down to one, whose last bit is even.
    private const long RawOfAnExactHalfToTheEvenFloatBelow = 256L;

    // 768 raw steps past one is the next tie, between 1 + 2^-23 and 1 + 2^-22. It goes up, because the last
    // bit of 1 + 2^-22 is the even one.
    private const long RawOfAnExactHalfToTheEvenFloatAbove = 768L;

    // The generator the benchmark loads draw from (Economicon.Cli.LoadGenerator), restated here: the test
    // project does not reference the CLI.
    private const ulong Multiplier = 6364136223846793005;
    private const ulong Increment = 1442695040888963407;

    private static IEnumerable<TestCaseData> Values()
    {
        yield return new TestCaseData(0L, "0.0000000000");
        yield return new TestCaseData(RawOne, "1.0000000000");
        yield return new TestCaseData(-RawOne, "-1.0000000000");
        yield return new TestCaseData(1L, "0.0000000002");
        yield return new TestCaseData(-1L, "-0.0000000002");
        yield return new TestCaseData(RawOne / 2, "0.5000000000");
        yield return new TestCaseData(-RawOne / 2, "-0.5000000000");
        yield return new TestCaseData(long.MinValue, "-2147483648.0000000000");

        // The largest value's eleventh place and below are 67..., so the tenth place is rounded up from 7 to
        // 8: text that truncated the digits it cannot print would end in 7.
        yield return new TestCaseData(long.MaxValue, "2147483647.9999999998");
        yield return new TestCaseData(0x1234_5678_9ABC_DEF0, "305419896.6044444405");
        yield return new TestCaseData(-0x0FED_CBA9_8765_4321, "-267242409.5288888889");
    }

    private static IEnumerable<TestCaseData> ExactHalves()
    {
        // Ties go to the even digit, as every rounded Fixed64 result does: 0.00048828125 down to ...2 and
        // 0.00146484375 up to ...8, both in either sign.
        yield return new TestCaseData(RawOfAnExactHalfDown, "0.0004882812");
        yield return new TestCaseData(-RawOfAnExactHalfDown, "-0.0004882812");
        yield return new TestCaseData(RawOfAnExactHalfUp, "0.0014648438");
        yield return new TestCaseData(-RawOfAnExactHalfUp, "-0.0014648438");
    }

    [TestCaseSource(nameof(Values))]
    [TestCaseSource(nameof(ExactHalves))]
    public void ToString_AValue_IsItsDecimalTextToTenPlaces(long raw, string expected)
    {
        Assert.That(Fixed64.FromRaw(raw).ToString(), Is.EqualTo(expected));
    }

    [TestCaseSource(nameof(Values))]
    [TestCaseSource(nameof(ExactHalves))]
    public void TryFormat_AValue_WritesTheSameTextAsToString(long raw, string expected)
    {
        Span<char> text = stackalloc char[Fixed64.LongestText];

        var fitted = Fixed64.FromRaw(raw).TryFormat(text, out var written);

        Assert.That(fitted, Is.True);
        Assert.That(text[..written].ToString(), Is.EqualTo(expected));
    }

    private static IEnumerable<TestCaseData> ValuesAtFewerPlaces()
    {
        // A price of the idle game's own market, as the market screen showed it before this: ten places of
        // 1.9041704354 read as money is 1.90, and the places below the second are rounded into it.
        yield return new TestCaseData(0x1_E777_B6B2L, 2, "1.90");
        yield return new TestCaseData(0x1_E777_B6B2L, 4, "1.9042");
        yield return new TestCaseData(0x1_E777_B6B2L, 0, "2");

        // Ten places asked for is the whole text, trailing zeros and all, which is what the overload without
        // places writes: the two must never drift apart.
        yield return new TestCaseData(0x1_E777_B6B2L, DecimalPlaces, "1.9041704354");

        // Zero places of a whole value keeps no point at all, and a value under a half comes out as zero.
        yield return new TestCaseData(RawOne, 0, "1");
        yield return new TestCaseData(RawOne / 4, 0, "0");

        // Rounding up carries into the whole number: 0.9999999998 to two places is one, and the largest
        // value of all rounds to the whole number above every value this type can hold.
        yield return new TestCaseData(RawOne - 1, 2, "1.00");
        yield return new TestCaseData(long.MaxValue, 2, "2147483648.00");
        yield return new TestCaseData(long.MinValue, 2, "-2147483648.00");

        // A negative that rounds to zero is written without its sign: a price shown as money reads "0.00",
        // never "-0.00", and the value it came from is untouched.
        yield return new TestCaseData(-1L, 2, "0.00");
        yield return new TestCaseData(-(RawOne / 4), 0, "0");
    }

    private static IEnumerable<TestCaseData> ExactHalvesAtFewerPlaces()
    {
        // A tie is representable only where the fraction is an eighth, a quarter or a half of the place
        // above: 0.125 at two places, 0.25 at one, 0.5 and 1.5 at none. Each goes to the even digit, as
        // every rounded Fixed64 result does.
        yield return new TestCaseData(RawOne / 8, 2, "0.12");
        yield return new TestCaseData(3 * (RawOne / 8), 2, "0.38");
        yield return new TestCaseData(-(RawOne / 8), 2, "-0.12");
        yield return new TestCaseData(RawOne / 4, 1, "0.2");
        yield return new TestCaseData(3 * (RawOne / 4), 1, "0.8");
        yield return new TestCaseData(RawOne / 2, 0, "0");
        yield return new TestCaseData(RawOne + (RawOne / 2), 0, "2");
        yield return new TestCaseData(-(RawOne + (RawOne / 2)), 0, "-2");
    }

    [TestCaseSource(nameof(ValuesAtFewerPlaces))]
    [TestCaseSource(nameof(ExactHalvesAtFewerPlaces))]
    public void TryFormat_AValueAtFewerPlaces_RoundsToThatManyRatherThanCuttingThem(
        long raw, int places, string expected)
    {
        Span<char> text = stackalloc char[Fixed64.LongestText];

        var fitted = Fixed64.FromRaw(raw).TryFormat(text, out var written, places);

        Assert.That(fitted, Is.True);
        Assert.That(text[..written].ToString(), Is.EqualTo(expected));
    }

    [TestCaseSource(nameof(Values))]
    [TestCaseSource(nameof(ExactHalves))]
    public void TryFormat_AValueAtEveryPlace_WritesTheSameTextAsTheOverloadWithoutPlaces(
        long raw, string expected)
    {
        Span<char> text = stackalloc char[Fixed64.LongestText];

        var fitted = Fixed64.FromRaw(raw).TryFormat(text, out var written, Fixed64.EveryPlace);

        Assert.That(fitted, Is.True);
        Assert.That(text[..written].ToString(), Is.EqualTo(expected));
    }

    [TestCase(-2)]
    [TestCase(DecimalPlaces + 1)]
    public void TryFormat_AtMorePlacesThanTheTypeHolds_Throws(int places)
    {
        Assert.That(
            () =>
            {
                Span<char> text = stackalloc char[Fixed64.LongestText];
                _ = Fixed64.One.TryFormat(text, out _, places);
            },
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void TryFormat_AtFewerPlacesIntoABufferOneShortOfThem_WritesNothingAndAnswersFalse()
    {
        Span<char> text = stackalloc char[3];
        text.Fill('#');

        var fitted = Fixed64.One.TryFormat(text, out var written, 2);

        Assert.That(fitted, Is.False);
        Assert.That(written, Is.Zero);
        Assert.That(text.ToString(), Is.EqualTo("###"));
    }

    [Test]
    public void TryFormat_TheLongestValueIntoABufferOfLongestText_FillsItExactly()
    {
        // The lowest value is the longest text there is: a sign, ten whole digits, the point and ten places.
        Span<char> text = stackalloc char[Fixed64.LongestText];

        var fitted = Fixed64.MinValue.TryFormat(text, out var written);

        Assert.That(fitted, Is.True);
        Assert.That(written, Is.EqualTo(Fixed64.LongestText));
    }

    [Test]
    public void TryFormat_ABufferOneShortOfTheText_WritesNothingAndAnswersFalse()
    {
        Span<char> text = stackalloc char[Fixed64.LongestText - 1];
        text.Fill('#');

        var fitted = Fixed64.MinValue.TryFormat(text, out var written);

        Assert.That(fitted, Is.False);
        Assert.That(written, Is.Zero);
        Assert.That(text.ToString(), Is.EqualTo(new string('#', Fixed64.LongestText - 1)));
    }

    [Test]
    public void TryFormat_UnderACultureThatWritesADecimalCommaAndItsOwnSign_IsTheSameText()
    {
        var was = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = ACultureThatWritesADecimalComma();
            Span<char> text = stackalloc char[Fixed64.LongestText];

            var fitted = Fixed64.FromRaw(-0x0FED_CBA9_8765_4321).TryFormat(text, out var written);

            Assert.That(fitted, Is.True);
            Assert.That(text[..written].ToString(), Is.EqualTo("-267242409.5288888889"));
        }
        finally
        {
            CultureInfo.CurrentCulture = was;
        }
    }

    [Test]
    public void ToString_OverTheGeneratedValues_IsTheExactValueRoundedToTenPlaces()
    {
        Assert.That(FirstTextThatIsNotTheReferences(), Is.Null);
    }

    [Test]
    public void ToString_OverTheGeneratedValues_PrintsTenPlacesForEveryOne()
    {
        Assert.That(FirstTextWithoutTenPlaces(), Is.Null);
    }

    [Test]
    public void ToString_NeighbouringValuesOneStepApart_NeverPrintTheSameText()
    {
        Assert.That(FirstNeighboursThatPrintAlike(), Is.Null);
    }

    [Test]
    public void ToString_UnderACultureThatWritesADecimalCommaAndItsOwnSign_IsTheSameText()
    {
        var was = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = ACultureThatWritesADecimalComma();

            Assert.That(Fixed64.FromRaw(-0x0FED_CBA9_8765_4321).ToString(), Is.EqualTo("-267242409.5288888889"));
        }
        finally
        {
            CultureInfo.CurrentCulture = was;
        }
    }

    [Test]
    public void ToDouble_One_IsOne()
    {
        Assert.That((double)Fixed64.One, Is.EqualTo(1.0));
    }

    [Test]
    public void ToDouble_TheSmallestStep_IsTwoToTheMinusThirtySecond()
    {
        // 2^-32 is exact in a double, so this one loses nothing.
        Assert.That((double)Fixed64.Epsilon, Is.EqualTo(1.0 / 4294967296.0));
    }

    [Test]
    public void ToDouble_AHalf_IsAHalf()
    {
        Assert.That((double)Fixed64.FromRaw(RawOne / 2), Is.EqualTo(0.5));
    }

    [Test]
    public void ToDouble_TheLowestValue_IsTheWholeNumberItIs()
    {
        Assert.That((double)Fixed64.MinValue, Is.EqualTo(-2147483648.0));
    }

    [Test]
    public void ToDouble_TheHighestValue_LosesTheLastPlacesToTheDoublesFiftyThreeBits()
    {
        // Why the conversion is display-only: a double carries 53 significant bits where a Fixed64 carries
        // 64, so the largest value arrives as the whole number above it, which no Fixed64 can even hold.
        Assert.That((double)Fixed64.MaxValue, Is.EqualTo(2147483648.0));
        Assert.That(Fixed64.MaxValue.ToString(), Is.EqualTo("2147483647.9999999998"));
    }

    [Test]
    public void ToFloat_Zero_IsZero()
    {
        Assert.That((float)Fixed64.Zero, Is.EqualTo(0f));
    }

    [Test]
    public void ToFloat_One_IsOne()
    {
        Assert.That((float)Fixed64.One, Is.EqualTo(1f));
    }

    [Test]
    public void ToFloat_MinusOne_IsMinusOne()
    {
        Assert.That((float)Fixed64.FromRaw(-RawOne), Is.EqualTo(-1f));
    }

    [Test]
    public void ToFloat_AHalf_IsAHalf()
    {
        Assert.That((float)Fixed64.FromRaw(RawOne / 2), Is.EqualTo(0.5f));
    }

    [Test]
    public void ToFloat_TheSmallestStep_IsTwoToTheMinusThirtySecond()
    {
        // 2^-32 is a float of its own - well above the smallest, 2^-126 - so this one loses nothing.
        Assert.That((float)Fixed64.Epsilon, Is.EqualTo(1f / 4294967296f));
    }

    [Test]
    public void ToFloat_TheLowestValue_IsTheWholeNumberItIs()
    {
        // -2^31 is a power of two, so a float holds it exactly however few significant bits it has.
        Assert.That((float)Fixed64.MinValue, Is.EqualTo(-2147483648f));
    }

    [Test]
    public void ToFloat_TheHighestValue_LosesTheLastPlacesToTheFloatsTwentyFourBits()
    {
        // Why this conversion is for presentation and nothing else: a float carries 24 significant bits
        // where a Fixed64 carries 64, so the largest value arrives as the whole number above it, which no
        // Fixed64 can even hold.
        Assert.That((float)Fixed64.MaxValue, Is.EqualTo(2147483648f));
        Assert.That(Fixed64.MaxValue.ToString(), Is.EqualTo("2147483647.9999999998"));
    }

    [TestCase(RawOne + 1, 1f)]
    [TestCase(-(RawOne + 1), -1f)]
    [TestCase(RawOne + RawOfAnExactHalfToTheEvenFloatBelow, 1f)]
    [TestCase(-(RawOne + RawOfAnExactHalfToTheEvenFloatBelow), -1f)]
    [TestCase(RawOne + RawOfAnExactHalfToTheEvenFloatAbove, 1.0000002384185791f)]
    [TestCase(-(RawOne + RawOfAnExactHalfToTheEvenFloatAbove), -1.0000002384185791f)]
    public void ToFloat_AValueBetweenTwoFloats_RoundsToTheNearestAndATieToTheEvenOne(long raw, float expected)
    {
        // Floats step by 2^-23 just above one, so a Fixed64 carries 512 of its own steps between two of
        // them. One step past one rounds back down to one; an exact half goes to whichever neighbour's last
        // bit is even, which is one itself below and 1 + 2^-22 above. Either sign rounds the same way.
        Assert.That((float)Fixed64.FromRaw(raw), Is.EqualTo(expected));
    }

    [Test]
    public void ToFloat_AValueJustUnderAFloatTie_RoundsOnceAndNotThroughADouble()
    {
        // Why the conversion to a float is its own and not a cast through the double one: rounding twice
        // rounds the wrong way. This value is one step under the halfway point between two floats, so the
        // float nearest it is the one below. Rounded to a double first it lands exactly on the halfway
        // point - a double's step here is 2^10 raw steps, so the one step vanishes - and the tie then goes
        // to the even neighbour, which is the one above.
        var justUnderATie = Fixed64.FromRaw((1L << 62) + (3L << 38) - 1);

        Assert.Multiple(() =>
        {
            Assert.That((float)justUnderATie, Is.EqualTo(1073741952f));
            Assert.That((float)(double)justUnderATie, Is.EqualTo(1073742080f));
        });
    }

    // A culture that writes 1,5 for one and a half, groups with a dot and marks a negative with its own sign:
    // text read through it would differ in the separator and in the sign. Built from the invariant culture
    // because the build runs with InvariantGlobalization on, where no named culture exists
    // (quality/Economicon.props).
    private static CultureInfo ACultureThatWritesADecimalComma()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NumberDecimalSeparator = ",";
        culture.NumberFormat.NumberGroupSeparator = ".";
        culture.NumberFormat.NegativeSign = "!";
        return culture;
    }

    // The exact value of a raw count of 2^-32 steps, rounded to ten decimal places, nearest and an exact half
    // to the even place, worked out over whole numbers with no rounding of its own: the magnitude times 10^10
    // over 2^32, as one division rather than a whole part and a fraction, so it shares nothing with how
    // Fixed64 arrives at the same text.
    private static string RoundedToTenPlaces(long raw)
    {
        var scale = BigInteger.Pow(10, DecimalPlaces);
        var numerator = BigInteger.Abs(raw) * scale;
        var denominator = BigInteger.One << 32;
        var places = BigInteger.DivRem(numerator, denominator, out var rest);
        if (rest * 2 > denominator || (rest * 2 == denominator && !places.IsEven))
        {
            places += BigInteger.One;
        }

        var whole = BigInteger.DivRem(places, scale, out var fraction);
        var sign = raw < 0 ? "-" : string.Empty;
        return sign
            + whole.ToString(CultureInfo.InvariantCulture)
            + "."
            + fraction.ToString("D" + DecimalPlaces.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }

    private static string? FirstTextThatIsNotTheReferences()
    {
        foreach (var raw in Generated())
        {
            var printed = Fixed64.FromRaw(raw).ToString();
            var reference = RoundedToTenPlaces(raw);
            if (!string.Equals(printed, reference, StringComparison.Ordinal))
            {
                return FormattableString.Invariant($"raw {raw} printed {printed}, the exact value is {reference}");
            }
        }

        return null;
    }

    private static string? FirstTextWithoutTenPlaces()
    {
        foreach (var raw in Generated())
        {
            var printed = Fixed64.FromRaw(raw).ToString();
            var point = printed.IndexOf('.', StringComparison.Ordinal);
            if (printed.Length - point - 1 != DecimalPlaces)
            {
                return FormattableString.Invariant($"raw {raw} printed {printed}");
            }
        }

        return null;
    }

    private static string? FirstNeighboursThatPrintAlike()
    {
        foreach (var raw in Generated())
        {
            // The largest value has no neighbour above it to print.
            if (raw == long.MaxValue)
            {
                continue;
            }

            var lower = Fixed64.FromRaw(raw).ToString();
            var upper = Fixed64.FromRaw(raw + 1).ToString();
            if (string.Equals(lower, upper, StringComparison.Ordinal))
            {
                return FormattableString.Invariant($"raw {raw} and {raw + 1} both printed {lower}");
            }
        }

        return null;
    }

    // The values the sweeps above run over: the edges every Fixed64 test uses, the exact halves, and 10,000
    // counter values, each also shifted down a place so every magnitude from the whole range to a single step
    // is reached - a text that is wrong for small values rather than for a corner is found too.
    private static IEnumerable<long> Generated()
    {
        foreach (var raw in Fixed64Reference.Raws)
        {
            yield return raw;
        }

        yield return RawOfAnExactHalfDown;
        yield return RawOfAnExactHalfUp;

        // The multiplier and increment of the generator the benchmark loads draw from (LoadGenerator).
        var state = 1UL;
        for (var value = 0; value < 10_000; value++)
        {
            state = unchecked((state * Multiplier) + Increment);
            yield return unchecked((long)state);

            // Shifted by the value's own place in the sweep, so the magnitudes cover every power of two
            // rather than only the large ones a full 64-bit word almost always is.
            yield return unchecked((long)state) >> (value % 64);
        }
    }
}
