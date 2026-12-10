// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// One fixture row per way a rule's text can be wrong, each with the exact place the parser must point at:
/// the pack, file and line the rule came from, and the column of the faulty character, counted from where
/// the rule starts in its line.
/// </summary>
public class RuleParserErrorTests
{
    private const int StartColumn = 20;

    private static readonly RulePosition Start = new("base", "defs/sample.json", 12, StartColumn);

    [TestCase("a % b", 2)]
    [TestCase("a ? b : c", 2)]
    [TestCase("a ^ 2", 2)]
    [TestCase("\"text\"", 0)]
    [TestCase("'x'", 0)]
    [TestCase("a[0]", 1)]
    [TestCase("{a}", 0)]
    [TestCase("a + é", 4)]
    [TestCase("a\nb", 1)]
    [TestCase("a\r+ b", 1)]
    [TestCase("a . b", 2)]
    [TestCase("a;", 1)]
    public void TryParse_ACharacterTheSyntaxForbids_IsAnErrorAtThatCharacter(string text, int offset)
    {
        var error = ErrorOf(text);

        AssertIs(error, RuleSyntaxErrorKind.ForbiddenCharacter, offset);
    }

    [TestCase("a = b", 2, "'=='")]
    [TestCase("a && b", 2, "'and'")]
    [TestCase("a || b", 2, "'or'")]
    [TestCase("!a", 0, "'not'")]
    public void TryParse_AnOperatorFromAnotherLanguage_NamesWhatToWriteInstead(string text, int offset, string instead)
    {
        var error = ErrorOf(text);

        AssertIs(error, RuleSyntaxErrorKind.ForbiddenCharacter, offset);
        Assert.That(error.Message, Does.Contain(instead));
    }

    [TestCase("", 0)]
    [TestCase("   ", 3)]
    [TestCase("a +", 3)]
    [TestCase("a + ", 4)]
    [TestCase("a and", 5)]
    [TestCase("not", 3)]
    [TestCase("-", 1)]
    [TestCase("(", 1)]
    [TestCase("max(a,", 6)]
    public void TryParse_ARuleThatEndsWhereAValueIsExpected_IsAnErrorAtItsEnd(string text, int offset)
    {
        var error = ErrorOf(text);

        AssertIs(error, RuleSyntaxErrorKind.UnexpectedEnd, offset);
    }

    [TestCase("(a + b", 0)]
    [TestCase("a + (b * (c - d)", 4)]
    [TestCase("((a", 1)]
    [TestCase("max(a, b", 3)]
    [TestCase("a + b)", 5)]
    [TestCase("a)", 1)]
    [TestCase("(a))", 3)]
    public void TryParse_AParenthesisWithoutItsPartner_IsAnErrorAtThatParenthesis(string text, int offset)
    {
        var error = ErrorOf(text);

        AssertIs(error, RuleSyntaxErrorKind.UnbalancedParenthesis, offset);
    }

    [TestCase("a + * b", 4)]
    [TestCase("* a", 0)]
    [TestCase("a == not b", 5)]
    [TestCase("()", 1)]
    [TestCase(")", 0)]
    [TestCase("max(, a)", 4)]
    [TestCase("max(a, )", 7)]
    [TestCase("a + )", 4)]
    [TestCase("a and or b", 6)]
    [TestCase(", a", 0)]
    [TestCase("a < > b", 4)]
    public void TryParse_AnOperatorWhereAValueIsExpected_IsAMissingOperandAtThatOperator(string text, int offset)
    {
        var error = ErrorOf(text);

        AssertIs(error, RuleSyntaxErrorKind.MissingOperand, offset);
    }

    [TestCase("a b", 2)]
    [TestCase("1 2", 2)]
    [TestCase("a not b", 2)]
    [TestCase("a true", 2)]
    [TestCase("a, b", 1)]
    [TestCase("(a, b)", 2)]
    [TestCase("max(a b)", 6)]
    [TestCase("sample.stock(1)", 12)]
    [TestCase("2 (3)", 2)]
    [TestCase("(a) (b)", 4)]
    public void TryParse_AValueWhereAnOperatorIsExpected_IsAnUnexpectedTokenAtThatValue(string text, int offset)
    {
        var error = ErrorOf(text);

        AssertIs(error, RuleSyntaxErrorKind.UnexpectedToken, offset);
    }

    [TestCase("a < b < c", 6)]
    [TestCase("a == b == c", 7)]
    [TestCase("a < b == c", 6)]
    [TestCase("a + 1 <= b >= c", 11)]
    [TestCase("(a != b != c)", 8)]
    public void TryParse_ASecondComparisonAfterAFirst_IsAnErrorAtTheSecond(string text, int offset)
    {
        var error = ErrorOf(text);

        AssertIs(error, RuleSyntaxErrorKind.ChainedComparison, offset);
    }

    [TestCase("1.", 1)]
    [TestCase("a + 1. ", 5)]
    [TestCase("5.a", 1)]
    [TestCase(".5", 0)]
    [TestCase("1.2.3", 3)]
    [TestCase("12abc", 2)]
    [TestCase("1_000", 1)]
    [TestCase("1.5x", 3)]
    [TestCase("1e5", 1)]
    [TestCase("0x10", 1)]
    public void TryParse_ANumberThatIsNotDigitsOrDigitsPointDigits_IsAMalformedNumberAtTheFaultyCharacter(
        string text, int offset)
    {
        var error = ErrorOf(text);

        AssertIs(error, RuleSyntaxErrorKind.MalformedNumber, offset);
    }

    [TestCase("9223372036854775808", 0)]
    [TestCase("-9223372036854775809", 0)]
    [TestCase("-(9223372036854775808)", 2)]
    [TestCase("1 - 9223372036854775808", 4)]
    [TestCase("a + 99999999999999999999999999", 4)]
    public void TryParse_AWholeNumberOutsideTheRangeOfLong_IsAnErrorAtTheNumber(string text, int offset)
    {
        var error = ErrorOf(text);

        AssertIs(error, RuleSyntaxErrorKind.IntegerOutOfRange, offset);
        Assert.That(error.Message, Does.Contain("9223372036854775807"));
    }

    [TestCase("self", 0)]
    [TestCase("self + 1", 0)]
    [TestCase("self(1)", 0)]
    [TestCase("self.a.b", 6)]
    [TestCase("a.", 1)]
    [TestCase("a..b", 1)]
    [TestCase("a.1", 1)]
    [TestCase("sample. stock", 6)]
    [TestCase("self.(a)", 4)]
    public void TryParse_ANameWithADotThatLeadsNowhere_IsAMalformedNameAtTheFault(string text, int offset)
    {
        var error = ErrorOf(text);

        AssertIs(error, RuleSyntaxErrorKind.MalformedName, offset);
    }

    // Each text holds two faults. Only the one a reader meets first, left to right, may come back: the
    // second is either a separate fault the modder will see on the next run, or a follow-on of the first.
    [TestCase("1 + + %", RuleSyntaxErrorKind.MissingOperand, 4)]
    [TestCase("a % b $ c", RuleSyntaxErrorKind.ForbiddenCharacter, 2)]
    [TestCase("(a + 1.) b)", RuleSyntaxErrorKind.MalformedNumber, 6)]
    [TestCase("a b ?", RuleSyntaxErrorKind.UnexpectedToken, 2)]
    [TestCase("a < b < 9223372036854775808", RuleSyntaxErrorKind.ChainedComparison, 6)]
    [TestCase("(a + 9223372036854775808", RuleSyntaxErrorKind.IntegerOutOfRange, 5)]
    [TestCase("self.a.b +", RuleSyntaxErrorKind.MalformedName, 6)]
    public void TryParse_ATextWithTwoFaults_ReportsOnlyTheFirst(string text, RuleSyntaxErrorKind kind, int offset)
    {
        var error = ErrorOf(text);

        AssertIs(error, kind, offset);
    }

    [Test]
    public void TryParse_AFault_GivesNoTree()
    {
        var parsed = RuleParser.TryParse("a +", Start, out var tree, out _);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(tree, Is.Null);
        });
    }

    private static RuleSyntaxError ErrorOf(string text)
    {
        var parsed = RuleParser.TryParse(text, Start, out var tree, out var error);

        Assert.That(parsed, Is.False, () => $"'{text}' parsed as {tree}");
        return error!;
    }

    private static void AssertIs(RuleSyntaxError error, RuleSyntaxErrorKind kind, int offset)
    {
        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(kind), error.Message);
            Assert.That(error.Position, Is.EqualTo(Start with { Column = StartColumn + offset }), error.Message);
            Assert.That(error.Message, Is.Not.Empty);
        });
    }
}
