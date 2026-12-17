// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// Every text the number grammar refuses, and the reason each is refused by. A modder's file is told what is
/// wrong with a number and not only that it is wrong, so this is the one table of refusals: one case per
/// reason, and a test that the table names every reason the parser has.
/// </summary>
public class NumberTextRefusalTests
{
    // A reason that applies to any number field: it comes out of reading the text itself, before the field's
    // type has any say.
    private static IEnumerable<TestCaseData> ReasonsOfAnyField()
    {
        yield return Refusal("", NumberTextFault.Empty);
        yield return Refusal("-", NumberTextFault.SignWithoutDigits);
        yield return Refusal("1.2.3", NumberTextFault.MoreThanOnePoint);
        yield return Refusal(".5", NumberTextFault.NoDigitBeforeThePoint);
        yield return Refusal("1.", NumberTextFault.NoDigitAfterThePoint);
        yield return Refusal("01", NumberTextFault.LeadingZero);
        yield return Refusal("1e5", NumberTextFault.ExponentNotAccepted);
        yield return Refusal(OneDigitPastTheLimit, NumberTextFault.TooManyDigits);

        // One reason, many characters: anything a number cannot hold. A space either side, the sign JSON
        // itself refuses, a second sign, the thousands and decimal separators of other writings, a word, and
        // a digit of another script - a parser that asked the culture or called a framework number reader
        // would take several of these.
        foreach (var text in (string[])[" 1", "1 ", "+1", "1-2", "1,5", "1'000", "NaN", "١"])
        {
            yield return Refusal(text, NumberTextFault.UnexpectedCharacter);
        }
    }

    // A reason only a Fixed64 field has: the text names a value, but not one of its steps.
    private static IEnumerable<TestCaseData> ReasonsOfAStepField()
    {
        yield return Refusal("2147483648", NumberTextFault.OutOfRange);
        yield return Refusal("-2147483649", NumberTextFault.OutOfRange);

        // In range as written, but the nearest step to it is the first one outside: rounding has to be done
        // before the range is judged, or these two read as the end of the range instead of as a mistake.
        yield return Refusal("2147483647.99999999999", NumberTextFault.OutOfRange);
        yield return Refusal("-2147483648.0000000003", NumberTextFault.OutOfRange);
    }

    // A reason only a whole-number field has.
    private static IEnumerable<TestCaseData> ReasonsOfAWholeNumberField()
    {
        // A whole-number field takes no point at all, not even one with nothing but zeros past it: a count
        // written 1.5 is a mistake in the file, and 5.0 is a modder writing a Fixed64's text in the wrong
        // field.
        yield return Refusal("1.5", NumberTextFault.PointInAWholeNumber);
        yield return Refusal("5.0", NumberTextFault.PointInAWholeNumber);

        yield return Refusal("9223372036854775808", NumberTextFault.OutOfRange);
        yield return Refusal("-9223372036854775809", NumberTextFault.OutOfRange);
    }

    [TestCaseSource(nameof(ReasonsOfAnyField))]
    [TestCaseSource(nameof(ReasonsOfAStepField))]
    public void TryParseFixed64_ARefusedText_IsRefusedNamingTheReason(string text, NumberTextFault reason)
    {
        var read = NumberText.TryParseFixed64(text, out _, out var fault);

        Assert.That(read, Is.False);
        Assert.That(fault, Is.EqualTo(reason));
    }

    [TestCaseSource(nameof(ReasonsOfAnyField))]
    [TestCaseSource(nameof(ReasonsOfAWholeNumberField))]
    public void TryParseWhole_ARefusedText_IsRefusedNamingTheReason(string text, NumberTextFault reason)
    {
        var read = NumberText.TryParseWhole(text, out _, out var fault);

        Assert.That(read, Is.False);
        Assert.That(fault, Is.EqualTo(reason));
    }

    // The table has to be complete, or a reason could be added to the parser and never be shown to have a
    // text that reaches it. Every name but None, which is what a text that was read carries.
    [Test]
    public void EveryReasonTheParserHas_HasARefusedTextInThisTable()
    {
        var named = Enum.GetValues<NumberTextFault>()
            .Where(reason => reason != NumberTextFault.None)
            .Order();

        Assert.That(ReasonsInTheTable(), Is.EquivalentTo(named));
    }

    // A content error puts this clause in front of the modder who has to fix the file, so every reason has
    // words of its own and none of them is a name out of the code.
    [Test]
    public void SaidPlainly_EveryReasonTheParserHas_IsASentenceAndNotTheNameOfTheReason()
    {
        var said = Enum.GetValues<NumberTextFault>()
            .Where(reason => reason != NumberTextFault.None)
            .Select(reason => (reason, said: NumberText.SaidPlainly(reason)))
            .ToArray();

        Assert.Multiple(() =>
        {
            foreach (var (reason, words) in said)
            {
                Assert.That(words, Does.Contain(" "), reason.ToString());
                Assert.That(words, Is.Not.EqualTo(reason.ToString()));
            }

            Assert.That(said.Select(each => each.said).Distinct(StringComparer.Ordinal).Count(),
                Is.EqualTo(said.Length),
                "every reason says something of its own");
        });
    }

    [Test]
    public void SaidPlainly_TheReasonAWholeNumberFieldRefusesAFraction_SaysWhatIsWrongWithIt()
    {
        Assert.That(NumberText.SaidPlainly(NumberTextFault.PointInAWholeNumber),
            Is.EqualTo("a count is a whole number, so it holds no decimal point"));
    }

    // The point of a limit on digits is that an untrusted file cannot ask the parser to work through an
    // unbounded number of them. It still has to hold every digit of the longest tie and of the long fractions
    // the goal names, so the limit cannot fall below a hundred digits.
    [Test]
    public void MaxDigits_AgainstTheHundredDigitsAContentFileMayHold_IsAtLeastThatMany()
    {
        Assert.That(NumberText.MaxDigits, Is.GreaterThanOrEqualTo(HundredDigitsTheGoalAsksFor));
    }

    // A text of exactly the limit is read, so the limit is the first count refused and not the last accepted.
    // Its value is a fraction of a step below one, so the nearest step is one itself.
    [Test]
    public void TryParseFixed64_AsManyDigitsAsTheLimitAllows_IsRead()
    {
        var read = NumberText.TryParseFixed64(TheDigitLimitExactly, out var value, out var fault);

        Assert.That(read, Is.True, FormattableString.Invariant($"fault {fault}"));
        Assert.That(value.Raw, Is.EqualTo(1L << 32));
    }

    // The reason is named in Turkish too: a parser that lower-cased the exponent letter by the current
    // culture's rules would turn the dotless I of tr-TR into something its own comparison no longer matches.
    [Test]
    public void TryParseFixed64_AnExponentUnderATurkishCulture_IsStillTheExponentReason()
    {
        using var turkish = new WhileTheCultureIs("tr-TR");

        Assert.That(NumberText.TryParseFixed64("1E5", out _, out var fault), Is.False);
        Assert.That(fault, Is.EqualTo(NumberTextFault.ExponentNotAccepted));
    }

    private const int HundredDigitsTheGoalAsksFor = 100;

    private const int ShortEnoughToName = 24;

    // A fraction of as many digits as the limit allows: the leading zero of the whole part is the first of
    // them, so the fraction is one digit shorter than the limit.
    private static readonly string TheDigitLimitExactly = "0." + new string('9', NumberText.MaxDigits - 1);

    private static readonly string OneDigitPastTheLimit = "0." + new string('9', NumberText.MaxDigits);

    // A case's name is the text itself, so a failure says which text was refused wrongly. The texts that
    // reach the digit limit are hundreds of characters long, and their length is what names them instead.
    private static TestCaseData Refusal(string text, NumberTextFault reason) =>
        new TestCaseData(text, reason).SetArgDisplayNames(
            text.Length <= ShortEnoughToName
                ? $"\"{text}\""
                : FormattableString.Invariant($"{text.Length} characters"),
            reason.ToString());

    private static IEnumerable<NumberTextFault> ReasonsInTheTable() =>
        ReasonsOfAnyField()
            .Concat(ReasonsOfAStepField())
            .Concat(ReasonsOfAWholeNumberField())
            .Select(refusal => (NumberTextFault)refusal.Arguments[1]!)
            .Distinct()
            .Order();
}
