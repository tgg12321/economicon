// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// How a <see cref="Fixed64"/> is read by a person: its decimal text, which is the form <c>econ</c>'s JSON
/// carries, and its one conversion out to a <c>double</c>, which is for display and nothing else.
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
