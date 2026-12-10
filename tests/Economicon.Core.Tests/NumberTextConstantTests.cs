// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The cheapest proof that reading numbers is integer-only in fact and not only by inspection: a fixed set of
/// texts, read by both parsers, folded into one value that a machine cannot disagree about. A parser that
/// reached a value through a float, a double or the current culture would fold to something else on another
/// operating system, processor or framework version, and the three operating-system jobs of CI compare the
/// same constant. The constant and how the set is made are in work/m3-defs-binding/progress.md (T2).
/// </summary>
public class NumberTextConstantTests
{
    /// <summary>
    /// What the texts fold to. A change here is a change in what some text reads as, or in the set itself;
    /// either way the number below is the one to work out again and explain, never to paste from a failure.
    /// </summary>
    private const ulong WhatTheTextsFoldTo = 8699905869311167563;

    private const int GeneratedTexts = 100_000;

    // The generator the sweeps draw from (Economicon.Cli.LoadGenerator), restated here: the test project does
    // not reference the CLI.
    private const ulong Multiplier = 6364136223846793005;
    private const ulong Increment = 1442695040888963407;

    // FNV-1a's 64-bit offset basis and prime, the same fold Fixed64FingerprintTests uses for the same job.
    // It has to be exact and the same everywhere, so it is integer multiplication and exclusive-or and
    // nothing else - no hash code of a string or an object, whose value differs per process.
    private const ulong FoldBasis = 14695981039346656037;
    private const ulong FoldPrime = 1099511628211;

    // Nineteen whole digits reach past a Fixed64's range and up to a long's; forty places are well past the
    // ten that tell two steps apart. One text in seven is broken on purpose, so the refusals are folded in
    // too and not only the values.
    private const int MostWholeDigits = 19;
    private const int MostPlaces = 40;
    private const int OneTextInThisManyIsBroken = 7;

    [Test]
    public void TryParse_OverTheFixedSetOfTexts_FoldsToTheConstantEveryMachineMustReach()
    {
        Assert.That(FoldedOverTheTexts(), Is.EqualTo(WhatTheTextsFoldTo));
    }

    // The constant is only worth committing if it is the value a correct parser has to reach, so the same set
    // is read a second way: the grammar as a pattern and the value over BigInteger. Every text in the set,
    // broken ones included, is checked against that - which is what says the fold below pins a right answer
    // and not a wrong one agreed with itself. The fold itself is 97 to 260 ms on the owner's PC, depending on
    // how busy it is, and stays in the fast tier so the gate catches drift between two steps; the two sweeps
    // below are 214 ms and 73 ms there, which a slower CI runner could carry close to the fast tier's
    // one-second limit, so they run in the slow one.
    [Test]
    [Category("Slow")]
    public void TryParseFixed64_OverTheFixedSetOfTexts_IsWhatBigIntegerSaysTheTextNames()
    {
        Assert.That(FirstTextTheStepParserDisagreedAbout(), Is.Null);
    }

    [Test]
    [Category("Slow")]
    public void TryParseWhole_OverTheFixedSetOfTexts_IsWhatBigIntegerSaysTheTextNames()
    {
        Assert.That(FirstTextTheWholeNumberParserDisagreedAbout(), Is.Null);
    }

    private static string? FirstTextTheStepParserDisagreedAbout()
    {
        foreach (var text in Texts())
        {
            var read = NumberText.TryParseFixed64(text, out var value, out var fault);
            var nearest = ExactlyWhatTheTextNames.IsANumber(text)
                ? ExactlyWhatTheTextNames.NearestStep(text)
                : null;
            if (read != nearest.HasValue || (read && value.Raw != nearest!.Value))
            {
                return Disagreement(text, read, read ? value.Raw : null, fault, nearest);
            }
        }

        return null;
    }

    private static string? FirstTextTheWholeNumberParserDisagreedAbout()
    {
        foreach (var text in Texts())
        {
            var read = NumberText.TryParseWhole(text, out var count, out var fault);
            var named = ExactlyWhatTheTextNames.IsANumber(text)
                ? ExactlyWhatTheTextNames.WholeNumber(text)
                : null;
            if (read != named.HasValue || (read && count != named!.Value))
            {
                return Disagreement(text, read, read ? count : null, fault, named);
            }
        }

        return null;
    }

    private static string Disagreement(string text, bool read, long? value, NumberTextFault fault, long? named) =>
        FormattableString.Invariant(
            $"\"{text}\" read as {(read ? value : null)} (fault {fault}), but names {named}");

    // The outcome of both parsers over every text, folded with the text itself: folding the text in means a
    // generator that produced different characters somewhere - because it asked a culture, say - shows up as
    // a different constant rather than as a silent change in what was read.
    private static ulong FoldedOverTheTexts()
    {
        var fold = FoldBasis;
        foreach (var text in Texts())
        {
            foreach (var character in text)
            {
                fold = Mixed(fold, character);
            }

            var step = NumberText.TryParseFixed64(text, out var value, out var stepFault);
            fold = Mixed(fold, step ? 1u : 0u);
            fold = Mixed(fold, unchecked((ulong)value.Raw));
            fold = Mixed(fold, (ulong)stepFault);

            var whole = NumberText.TryParseWhole(text, out var count, out var wholeFault);
            fold = Mixed(fold, whole ? 1u : 0u);
            fold = Mixed(fold, unchecked((ulong)count));
            fold = Mixed(fold, (ulong)wholeFault);
        }

        return fold;
    }

    private static ulong Mixed(ulong fold, ulong word) => unchecked((fold ^ word) * FoldPrime);

    private static IEnumerable<string> Texts()
    {
        foreach (var text in Edges())
        {
            yield return text;
        }

        var state = 1UL;
        for (var number = 0; number < GeneratedTexts; number++)
        {
            yield return TextOf(ref state, number);
        }
    }

    // The texts worth naming: both ends of both ranges and the first text outside each, the values the goal
    // names, the ties and the long digit strings around them, the digit limit either side of itself, and one
    // text for every reason a number is refused.
    private static IEnumerable<string> Edges()
    {
        yield return "0";
        yield return "-0";
        yield return "1";
        yield return "-1";
        yield return "0.5";
        yield return "-0.5";
        yield return "0.1";
        yield return "-0.1";
        yield return "0.0000000002";
        yield return "2147483647.9999999998";
        yield return "-2147483648.0000000000";
        yield return "2147483648";
        yield return "-2147483649";
        yield return "2147483647.99999999999";
        yield return "-2147483648.0000000003";
        yield return "9223372036854775807";
        yield return "-9223372036854775808";
        yield return "9223372036854775808";
        yield return "-9223372036854775809";
        yield return ATieWhoseLowerStepIsEven;
        yield return "-" + ATieWhoseLowerStepIsEven;
        yield return ATieWhoseUpperStepIsEven;
        yield return ATieAHundredDigitsLong;
        yield return JustPastATieAHundredDigitsLong;
        yield return TheDigitLimitExactly;
        yield return OneDigitPastTheDigitLimit;
        yield return "";
        yield return "-";
        yield return ".5";
        yield return "1.";
        yield return "01";
        yield return "1e5";
        yield return "1E5";
        yield return "1.2.3";
        yield return " 1";
        yield return "+1";
        yield return "1,5";
        yield return "NaN";
    }

    // 1/2^33 and 3/2^33 written out: halfway between the steps 0 and 1, whose lower neighbour is the even
    // one, and between 1 and 2, whose upper neighbour is.
    private const string ATieWhoseLowerStepIsEven = "0.000000000116415321826934814453125";
    private const string ATieWhoseUpperStepIsEven = "0.000000000349245965480804443359375";

    private const int PlacesOfATie = 33;
    private const int LongDigits = 100;

    private static readonly string ATieAHundredDigitsLong =
        ATieWhoseLowerStepIsEven + new string('0', LongDigits - PlacesOfATie);

    private static readonly string JustPastATieAHundredDigitsLong =
        ATieWhoseLowerStepIsEven + new string('0', LongDigits - PlacesOfATie - 1) + "1";

    // A fraction of as many digits as the limit allows: the leading zero of the whole part is the first of
    // them, so the fraction is one digit shorter than the limit.
    private static readonly string TheDigitLimitExactly = "0." + new string('9', NumberText.MaxDigits - 1);

    private static readonly string OneDigitPastTheDigitLimit = "0." + new string('9', NumberText.MaxDigits);

    // A text of every shape a content file can hold, and every seventh one broken in one of the ways a file
    // is broken. Built a character at a time, never through a number's own writing, so the set is the same
    // text whatever culture the machine runs under.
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

        return number % OneTextInThisManyIsBroken == 0 ? Broken(ref state, text) : text.ToString();
    }

    private static string Broken(ref ulong state, StringBuilder text)
    {
        state = unchecked((state * Multiplier) + Increment);
        var at = text.Length == 0 ? 0 : (int)(state >> 40) % text.Length;
        return (state % 6) switch
        {
            0 => text.Insert(at, ' ').ToString(),
            1 => text.Insert(at, '.').ToString(),
            2 => text.Insert(at, 'e').ToString(),
            3 => text.Insert(at, '+').ToString(),
            4 => text.Insert(0, '0').ToString(),
            _ => text.ToString(0, at),
        };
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
