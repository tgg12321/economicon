// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using CsCheck;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// A content pack is untrusted input (design §8), so the number reader is run over texts nobody wrote on
/// purpose: well-formed numbers, well-formed numbers with one character moved or added, strings of the
/// characters a number is nearly made of, strings of anything at all, and digit strings long past the limit.
/// Whatever comes in, the reader either reads it or refuses it naming the reason, in bounded time, and never
/// throws and never runs out of stack.
/// </summary>
[Category("Slow")]
public class NumberTextFuzzTests
{
    // The goal asks for at least a hundred thousand number texts.
    private const long TextsToTry = 100_000;

    // One input is one text through two parsers, which is microseconds. A second is four orders of magnitude
    // over that: it catches a reader that got stuck on some text, not a slow machine.
    private const int MostMillisecondsForOneText = 1000;

    // Past the digit limit of 256, so the limit is reached and reported rather than only reasoned about.
    private const int MostDigits = 400;

    private const int MostCharacters = 300;

    // The characters that nearly belong to a number: the exponent letters, the signs, the separators other
    // writings use, and the space either side of one.
    private const string WhatNearlyBelongsToANumber = "0123456789.-+eE,' \t_";

    [Test]
    public void TryParse_OverGeneratedAndMutatedTexts_EitherReadsTheTextOrRefusesItNamingTheReason() =>
        Check.Sample(
            Texts(),
            text =>
            {
                var started = Stopwatch.GetTimestamp();

                var step = NumberText.TryParseFixed64(text, out _, out var stepFault);
                var whole = NumberText.TryParseWhole(text, out _, out var wholeFault);

                var taken = Stopwatch.GetElapsedTime(started);
                Assert.Multiple(() =>
                {
                    Assert.That(
                        taken.TotalMilliseconds,
                        Is.LessThan(MostMillisecondsForOneText),
                        "one text took longer than a text may take");
                    Assert.That(step, Is.EqualTo(stepFault == NumberTextFault.None), "a step read with a reason, or refused without one");
                    Assert.That(whole, Is.EqualTo(wholeFault == NumberTextFault.None), "a count read with a reason, or refused without one");
                    Assert.That(StepReasonAgreesWithTheGrammar(text, step, stepFault), Is.True, "a step read against the grammar");
                    Assert.That(WholeReasonAgreesWithTheGrammar(text, whole, wholeFault), Is.True, "a count read against the grammar");
                });
            },
            writeLine: TestContext.Out.WriteLine,
            iter: TextsToTry,

            // One thread, so the time one text took is the time it took and not the time it waited, and so a
            // seed replays the run it came from.
            threads: 1);

    // A text the grammar calls a number is read, unless no step of a Fixed64 is near enough to it to hold it;
    // a text the grammar refuses is never read. The grammar is read a second way here (a pattern, not a
    // scan), so this is the reader checked against the rule and not against itself.
    private static bool StepReasonAgreesWithTheGrammar(string text, bool read, NumberTextFault fault) =>
        ExactlyWhatTheTextNames.IsANumber(text)
            ? read || fault == NumberTextFault.OutOfRange
            : !read;

    // The same, and a whole-number field refuses the point a Fixed64 field reads.
    private static bool WholeReasonAgreesWithTheGrammar(string text, bool read, NumberTextFault fault) =>
        ExactlyWhatTheTextNames.IsANumber(text)
            ? read || fault is NumberTextFault.OutOfRange or NumberTextFault.PointInAWholeNumber
            : !read;

    private static Gen<string> Texts() =>
        Gen.Frequency(
            (4, WellFormed()),
            (4, Mutated()),
            (3, OfWhatNearlyBelongsToANumber()),
            (2, OfLongDigitStrings()),
            (1, OfAnything()));

    // A number the grammar accepts, except that its digit count is free to pass the limit.
    private static Gen<string> WellFormed() =>
        Gen.Select(
            Gen.Bool,
            Gen.Char['0', '9'],
            Digits(),
            Digits(),
            (negative, lead, whole, fraction) =>
                (negative ? "-" : string.Empty)
                + (whole.Length == 0 ? lead.ToString() : LeadThatIsNotAZero(lead) + whole)
                + (fraction.Length == 0 ? string.Empty : "." + fraction));

    // A well-formed number with one character added, replaced or cut: the shape a modder's typo takes, and
    // the shape that reaches the refusals a wholly random string almost never does.
    private static Gen<string> Mutated() =>
        Gen.Select(
            WellFormed(),
            Gen.Int[0, MostCharacters],
            Gen.Int[0, 2],
            Gen.Char[WhatNearlyBelongsToANumber],
            (text, where, how, character) => MutatedAt(text, where % (text.Length + 1), how, character));

    private static Gen<string> OfWhatNearlyBelongsToANumber() => Gen.String[WhatNearlyBelongsToANumber];

    private static Gen<string> OfLongDigitStrings() =>
        Gen.Select(Gen.Bool, Digits(), (fraction, digits) => fraction ? "0." + digits : "1" + digits);

    private static Gen<string> OfAnything() => Gen.String[0, MostCharacters];

    private static Gen<string> Digits() =>
        Gen.Char['0', '9'].Array[0, MostDigits].Select(digits => new string(digits));

    private static char LeadThatIsNotAZero(char lead) => lead == '0' ? '1' : lead;

    private static string MutatedAt(string text, int where, int how, char character) => how switch
    {
        0 => text.Insert(where, character.ToString()),
        1 => where == text.Length ? text : string.Concat(text.AsSpan(0, where), character.ToString(), text.AsSpan(where + 1)),
        _ => where == text.Length ? text : text.Remove(where, 1),
    };
}
