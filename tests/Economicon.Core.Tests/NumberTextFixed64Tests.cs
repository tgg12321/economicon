// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using System.Text;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// Reading the decimal text a content file holds into a <see cref="Fixed64"/>: the value nearest the text,
/// an exact half to the even step, and out of range when the nearest step is not one a <see cref="Fixed64"/>
/// holds. A modder writes <c>0.1</c> and every machine must arrive at the same step.
/// </summary>
public class NumberTextFixed64Tests
{
    // 2^32 steps to the whole number, restated here rather than read from Fixed64 so the values below are
    // fixed by the test and not by the type under test.
    private const long RawOne = 1L << 32;

    // A tie is a text whose exact value sits exactly halfway between two steps, (2m+1)/2^33. Writing that
    // over ten: (2m+1)*5^33/10^33, so every tie is 33 decimal places long and ends in 5^33's last digit.
    // 5^33 is 116415321826934814453125, the text below with its nine leading zeros: 1/2^33, halfway between
    // the steps 0 and 1, whose lower neighbour is the even one.
    private const string ATieWhoseLowerStepIsEven = "0.000000000116415321826934814453125";

    // 3/2^33, halfway between the steps 1 and 2: the upper neighbour is the even one.
    private const string ATieWhoseUpperStepIsEven = "0.000000000349245965480804443359375";

    // 201/2^33 and 203/2^33, the same two ties away from zero: halfway between 100 and 101, whose lower
    // neighbour is even, and between 101 and 102, whose upper neighbour is.
    private const string ATieAtAHundredSteps = "0.000000023399479687213897705078125";
    private const string ATieAtAHundredAndOneSteps = "0.000000023632310330867767333984375";

    // The digits a tie carries, so the texts below reach a hundred places by padding past it.
    private const int PlacesOfATie = 33;
    private const int LongDigits = 100;

    // The generator the sweeps draw from (Economicon.Cli.LoadGenerator), restated here: the test project does
    // not reference the CLI.
    private const ulong Multiplier = 6364136223846793005;
    private const ulong Increment = 1442695040888963407;

    private const int GeneratedTexts = 5_000;

    // The whole numbers a Fixed64 holds run to 2^31 in magnitude, so ten digits is the most a whole part can
    // carry, and forty places past the point is well past the ten that tell two steps apart.
    private const int MostWholeDigits = 10;
    private const int MostPlaces = 40;

    // The same tie as ATieWhoseLowerStepIsEven, padded to a hundred places: still exactly halfway, so still
    // the even step. Every one of the hundred digits has to be read to know that.
    private static readonly string ATieAHundredDigitsLong =
        ATieWhoseLowerStepIsEven + new string('0', LongDigits - PlacesOfATie);

    // The same hundred places with the last one a 1: a hair above the tie, so the nearest step is the upper
    // one and not the even one. A parser that stopped reading digits early would call this a tie.
    private static readonly string JustPastATieAHundredDigitsLong =
        ATieWhoseLowerStepIsEven + new string('0', LongDigits - PlacesOfATie - 1) + "1";

    private static IEnumerable<TestCaseData> Values()
    {
        yield return new TestCaseData("0", 0L);
        yield return new TestCaseData("-0", 0L);
        yield return new TestCaseData("1", RawOne);
        yield return new TestCaseData("-1", -RawOne);
        yield return new TestCaseData("0.5", RawOne / 2);
        yield return new TestCaseData("-0.5", -RawOne / 2);
        yield return new TestCaseData("2147483647.9999999998", long.MaxValue);
        yield return new TestCaseData("-2147483648.0000000000", long.MinValue);

        // A tenth is not a binary fraction, so it rounds: 0.1*2^32 is 429496729.6, and the nearest step is
        // the one above. This is the number the goal names, and reading it is no error.
        yield return new TestCaseData("0.1", 429_496_730L);
        yield return new TestCaseData("-0.1", -429_496_730L);

        // The smallest step's own text, 0.0000000002, is 0.86 of a step: the nearest step is the first one.
        yield return new TestCaseData("0.0000000002", 1L);
    }

    private static IEnumerable<TestCaseData> Ties()
    {
        yield return new TestCaseData(ATieWhoseLowerStepIsEven, 0L);
        yield return new TestCaseData("-" + ATieWhoseLowerStepIsEven, 0L);
        yield return new TestCaseData(ATieWhoseUpperStepIsEven, 2L);
        yield return new TestCaseData("-" + ATieWhoseUpperStepIsEven, -2L);
        yield return new TestCaseData(ATieAtAHundredSteps, 100L);
        yield return new TestCaseData("-" + ATieAtAHundredSteps, -100L);
        yield return new TestCaseData(ATieAtAHundredAndOneSteps, 102L);
        yield return new TestCaseData("-" + ATieAtAHundredAndOneSteps, -102L);
    }

    [TestCaseSource(nameof(Values))]
    [TestCaseSource(nameof(Ties))]
    public void TryParseFixed64_ADecimalText_IsTheNearestStepWithAnExactHalfToTheEvenOne(string text, long raw)
    {
        var read = NumberText.TryParseFixed64(text, out var value, out var fault);

        Assert.That(read, Is.True, FormattableString.Invariant($"fault {fault}"));
        Assert.That(value.Raw, Is.EqualTo(raw));
    }

    [Test]
    public void TryParseFixed64_ATieWrittenToAHundredPlaces_IsStillTheEvenStep()
    {
        Assert.That(NumberText.TryParseFixed64(ATieAHundredDigitsLong, out var value, out _), Is.True);
        Assert.That(value.Raw, Is.Zero);
    }

    [Test]
    public void TryParseFixed64_AHundredPlacesWhoseOnlyDigitPastTheTieIsTheLast_IsTheStepAboveTheTie()
    {
        Assert.That(NumberText.TryParseFixed64(JustPastATieAHundredDigitsLong, out var value, out _), Is.True);
        Assert.That(value.Raw, Is.EqualTo(1L));
    }

    [TestCase("2147483648", TestName = "the first whole number past the range")]
    [TestCase("-2147483649", TestName = "the first whole number below the range")]
    [TestCase("2147483647.99999999999", TestName = "a text whose nearest step is one past the range")]
    [TestCase("-2147483648.0000000003", TestName = "a text whose nearest step is one below the range")]
    public void TryParseFixed64_TextWhoseNearestStepIsOutsideTheRange_IsOutOfRange(string text)
    {
        var read = NumberText.TryParseFixed64(text, out _, out var fault);

        Assert.That(read, Is.False);
        Assert.That(fault, Is.EqualTo(NumberTextFault.OutOfRange));
    }

    [Test]
    public void TryParseFixed64_OverTheGeneratedTexts_IsTheExactValueRoundedToTheNearestStep()
    {
        Assert.That(FirstTextThatIsNotItsNearestStep(), Is.Null);
    }

    // The exact value of a decimal text rounded to the nearest 2^-32 step, an exact half to the even step,
    // worked out over whole numbers: the digits times 2^32 over ten to the places, as one division. It shares
    // nothing with how NumberText arrives at the same step, and it says when there is no step to arrive at.
    private static long? NearestStep(string text)
    {
        var negative = text[0] == '-';
        var body = negative ? text[1..] : text;
        var point = body.IndexOf('.', StringComparison.Ordinal);
        var whole = point < 0 ? body : body[..point];
        var places = point < 0 ? string.Empty : body[(point + 1)..];

        var scale = BigInteger.Pow(10, places.Length);
        var digits = (BigInteger.Parse(whole, CultureInfo.InvariantCulture) * scale)
            + (places.Length == 0 ? BigInteger.Zero : BigInteger.Parse(places, CultureInfo.InvariantCulture));
        var steps = BigInteger.DivRem(digits << 32, scale, out var rest);
        if ((rest * 2) > scale || ((rest * 2) == scale && !steps.IsEven))
        {
            steps += BigInteger.One;
        }

        var signed = negative ? -steps : steps;
        return signed >= long.MinValue && signed <= long.MaxValue ? (long)signed : null;
    }

    private static string? FirstTextThatIsNotItsNearestStep()
    {
        foreach (var text in Generated())
        {
            var read = NumberText.TryParseFixed64(text, out var value, out var fault);
            var nearest = NearestStep(text);
            if (read != nearest.HasValue || (nearest.HasValue && value.Raw != nearest.Value))
            {
                return FormattableString.Invariant(
                    $"{text} read as {(read ? value.Raw.ToString(CultureInfo.InvariantCulture) : fault.ToString())}, the nearest step is {nearest}");
            }
        }

        return null;
    }

    // Texts of every shape a content file can hold: both signs, one to ten whole digits and none to forty
    // places, with the digits themselves from the counter generator so the sweep is the same run to run.
    private static IEnumerable<string> Generated()
    {
        var state = 1UL;
        for (var number = 0; number < GeneratedTexts; number++)
        {
            yield return TextOf(ref state, number);
        }
    }

    private static string TextOf(ref ulong state, int number)
    {
        var text = new StringBuilder();
        if (number % 2 == 1)
        {
            text.Append('-');
        }

        AppendDigits(ref state, text, 1 + (number % MostWholeDigits), leading: true);
        var places = number % (MostPlaces + 1);
        if (places > 0)
        {
            text.Append('.');
            AppendDigits(ref state, text, places, leading: false);
        }

        return text.ToString();
    }

    // A leading digit is never a zero, which the grammar refuses in a whole part of more than one digit.
    private static void AppendDigits(ref ulong state, StringBuilder text, int count, bool leading)
    {
        for (var digit = 0; digit < count; digit++)
        {
            state = unchecked((state * Multiplier) + Increment);
            var value = (int)(state >> 59) % 10;
            text.Append((char)('0' + (leading && digit == 0 && value == 0 ? 1 : value)));
        }
    }
}
