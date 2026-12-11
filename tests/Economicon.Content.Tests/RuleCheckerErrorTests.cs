// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// One fixture per way a rule that parses can still be wrong, each with the exact place the checker must
/// point at and the types or names its message must give.
/// </summary>
public class RuleCheckerErrorTests
{
    private const int StartColumn = 20;

    private static readonly RulePosition Start = new("base", "defs/sample.json", 12, StartColumn);

    [TestCase("sample.base * 2", 12, "Fixed64", "long")]
    [TestCase("sample.stock + 1.5", 13, "long", "Fixed64")]
    [TestCase("sample.stock < sample.base", 13, "long", "Fixed64")]
    [TestCase("sample.stock == sample.closed", 13, "long", "bool")]
    [TestCase("sample.closed != 0.0", 14, "bool", "Fixed64")]
    public void TryCheckFormula_OperandsOfDifferentTypes_IsAnErrorAtTheOperatorNamingBothTypes(
        string text, int offset, string left, string right)
    {
        var error = OnlyErrorOf(text);

        AssertIs(error, RuleTypeErrorKind.MixedOperands, offset);
        Assert.That(error.Message, Does.Contain($"a {left} on its left and a {right} on its right"));
    }

    [TestCase("sample.base * 2", "2.0")]
    [TestCase("-3 + sample.base", "-3.0")]
    [TestCase("sample.base < 10", "10.0")]
    public void TryCheckFormula_AWholeNumberBesideAFixed64_SaysHowToWriteItAsOne(string text, string instead)
    {
        var error = OnlyErrorOf(text);

        Assert.That(error.Message, Does.Contain($"write {instead}"));
    }

    [TestCase("sample.closed + true", 14, "'+'", "left", "bool")]
    [TestCase("sample.stock * true", 13, "'*'", "right", "bool")]
    [TestCase("true < false", 5, "'<'", "left", "bool")]
    [TestCase("1 >= true", 2, "'>='", "right", "bool")]
    [TestCase("sample.stock and true", 13, "'and'", "left", "long")]
    [TestCase("true or 1.5", 5, "'or'", "right", "Fixed64")]
    public void TryCheckFormula_AnOperatorOnATypeItDoesNotTake_IsAnErrorAtTheOperatorNamingTheSideAndType(
        string text, int offset, string @operator, string side, string type)
    {
        var error = OnlyErrorOf(text);

        AssertIs(error, RuleTypeErrorKind.OperatorNotForType, offset);
        Assert.That(error.Message, Does.Contain(@operator).And.Contain($"its {side} side is a {type}"));
    }

    [TestCase("not sample.stock", 0, "'not'", "long")]
    [TestCase("not 1.5", 0, "'not'", "Fixed64")]
    [TestCase("-sample.closed", 0, "'-'", "bool")]
    [TestCase("1 + -(true)", 4, "'-'", "bool")]
    public void TryCheckFormula_APrefixOperatorOnATypeItDoesNotTake_IsAnErrorAtTheOperatorNamingTheType(
        string text, int offset, string @operator, string type)
    {
        var error = OnlyErrorOf(text);

        AssertIs(error, RuleTypeErrorKind.OperatorNotForType, offset);
        Assert.That(error.Message, Does.Contain(@operator).And.Contain($"not a {type}"));
    }

    [TestCase("sqrt()", 0, "'sqrt' takes 1 argument, not 0")]
    [TestCase("abs(1, 2)", 0, "'abs' takes 1 argument, not 2")]
    [TestCase("1 + min(1)", 4, "'min' takes 2 arguments, not 1")]
    [TestCase("pow(2.0)", 0, "'pow' takes 2 arguments, not 1")]
    [TestCase("clamp(1, 2)", 0, "'clamp' takes 3 arguments, not 2")]
    [TestCase("clamp(1, 2, 3, 4)", 0, "'clamp' takes 3 arguments, not 4")]
    public void TryCheckFormula_AFunctionGivenTheWrongNumberOfArguments_IsAnErrorAtItsNameWithBothCounts(
        string text, int offset, string message)
    {
        var error = OnlyErrorOf(text);

        AssertIs(error, RuleTypeErrorKind.WrongArgumentCount, offset);
        Assert.That(error.Message, Does.Contain(message));
    }

    [TestCase("sqrt(4)", 5, "argument 1 of 'sqrt' is a long", "(Fixed64)")]
    [TestCase("floor(sample.stock)", 6, "argument 1 of 'floor' is a long", "(Fixed64)")]
    [TestCase("abs(true)", 4, "argument 1 of 'abs' is a bool", "(long) or (Fixed64)")]
    [TestCase("min(1, 2.0)", 7, "argument 2 of 'min' is a Fixed64", "(long, long) or (Fixed64, Fixed64)")]
    [TestCase("pow(2.0, 2)", 9, "argument 2 of 'pow' is a long", "(Fixed64, Fixed64)")]
    [TestCase("clamp(1.0, 0.0, 9)", 16, "argument 3 of 'clamp' is a long", "(long, long, long) or (Fixed64, Fixed64, Fixed64)")]
    [TestCase("sign(sample.closed)", 5, "argument 1 of 'sign' is a bool", "(long) or (Fixed64)")]
    public void TryCheckFormula_AFunctionGivenATypeItDoesNotTake_IsAnErrorAtThatArgumentNamingWhatItTakes(
        string text, int offset, string argument, string takes)
    {
        var error = OnlyErrorOf(text);

        AssertIs(error, RuleTypeErrorKind.WrongArgumentType, offset);
        Assert.That(error.Message, Does.Contain(argument).And.Contain(takes));
    }

    [TestCase("scale(sample.stock, 1.5)", 0, "'scale'")]
    [TestCase("1 + mod(7, 2)", 4, "'mod'")]
    [TestCase("Sqrt(4.0)", 0, "'Sqrt'")]
    public void TryCheckFormula_AFunctionOutsideTheList_IsAnErrorAtItsNameThatListsTheFunctions(
        string text, int offset, string name)
    {
        var error = OnlyErrorOf(text);

        AssertIs(error, RuleTypeErrorKind.UnknownFunction, offset);
        Assert.That(
            error.Message,
            Does.Contain(name).And.Contain(
                "abs, sign, min, max, clamp, floor, ceiling, round, truncate, sqrt, exp, log, pow"));
    }

    // A rule reached through this API carries no def, so a field of one resolves to nothing either.
    [TestCase("sample.stok + 1", 0, "'sample.stok'")]
    [TestCase("1 + stock", 4, "'stock'")]
    [TestCase("sample.Stock", 0, "'sample.Stock'")]
    [TestCase("abs(self.base)", 4, "'self.base'")]
    public void TryCheckFormula_ANameNobodyRegistered_IsAnErrorAtTheNameThatGivesIt(string text, int offset, string name)
    {
        var error = OnlyErrorOf(text);

        AssertIs(error, RuleTypeErrorKind.UnknownName, offset);
        Assert.That(error.Message, Does.Contain(name));
    }

    [TestCase("sample.secret", 0)]
    [TestCase("1 + sample.secret", 4)]
    public void TryCheckFormula_AValueRulesMayNotRead_IsAnErrorAtTheNameThatGivesIt(string text, int offset)
    {
        var error = OnlyErrorOf(text);

        AssertIs(error, RuleTypeErrorKind.NotReadable, offset);
        Assert.That(error.Message, Does.Contain("'sample.secret'"));
    }

    [TestCase("sample.stock + 1", 13, "long")]
    [TestCase("sample.base", 0, "Fixed64")]
    [TestCase("abs(1)", 0, "long")]
    public void TryCheckCondition_ARuleThatIsNotABool_IsAnErrorAtTheRuleNamingItsType(string text, int offset, string type)
    {
        var accepted = RuleChecker.TryCheckCondition(Parse(text), SampleValues.Catalogue, out var rule, out var errors);

        Assert.Multiple(() =>
        {
            Assert.That(accepted, Is.False);
            Assert.That(rule, Is.Null);
            Assert.That(errors, Has.Length.EqualTo(1));
        });
        AssertIs(errors[0], RuleTypeErrorKind.ConditionNotBool, offset);
        Assert.That(errors[0].Message, Does.Contain($"a {type}"));
    }

    [TestCase("sample.stock + 1", RuleValueType.Fixed64, 13, "a long", "a Fixed64")]
    [TestCase("sample.base", RuleValueType.Whole, 0, "a Fixed64", "a long")]
    [TestCase("sample.stock > 0", RuleValueType.Whole, 13, "a bool", "a long")]
    [TestCase("2", RuleValueType.Bool, 0, "a long", "a bool")]
    public void TryCheckFormula_ATypeItsTargetDoesNotExpect_IsAnErrorAtTheRuleNamingBothTypes(
        string text, RuleValueType expected, int offset, string given, string wanted)
    {
        var errors = ErrorsOf(text, expected);

        Assert.That(errors, Has.Length.EqualTo(1));
        AssertIs(errors[0], RuleTypeErrorKind.WrongResultType, offset);
        Assert.That(errors[0].Message, Does.Contain(given).And.Contain(wanted));
    }

    // '/' gives a Fixed64 even between two longs (questions.md A5, reversed 2026-12-10), so a modder who meant
    // whole-number division meets the fraction where a long is wanted: the error there names the '/' and says
    // how to get a long instead, wherever the '/' sits inside what is wrong.
    [TestCase("sample.stock / 2", RuleValueType.Whole, RuleTypeErrorKind.WrongResultType, 13, 13)]
    [TestCase("abs(-(sample.stock / 2))", RuleValueType.Whole, RuleTypeErrorKind.WrongResultType, 0, 19)]
    [TestCase("sample.stock / 2 + 1", RuleValueType.Whole, RuleTypeErrorKind.MixedOperands, 17, 13)]
    [TestCase("3 < sample.stock / 2", RuleValueType.Bool, RuleTypeErrorKind.MixedOperands, 2, 17)]
    [TestCase("min(sample.stock / 2, 3)", RuleValueType.Whole, RuleTypeErrorKind.WrongArgumentType, 22, 17)]
    public void TryCheckFormula_AFractionFromDividingWholeNumbersWhereALongIsWanted_NamesTheSlashAndSuggestsFloorDivide(
        string text, RuleValueType expected, RuleTypeErrorKind kind, int offset, int slash)
    {
        var errors = ErrorsOf(text, expected);

        Assert.That(errors, Has.Length.EqualTo(1));
        AssertIs(errors[0], kind, offset);
        Assert.That(
            errors[0].Message,
            Does.Contain($"the '/' at column {StartColumn + slash} gives a Fixed64 even between two longs")
                .And.Contain("write '//'")
                .And.Contain("round()"));
    }

    // A Fixed64 that no '/' of two longs made has nothing to say about division.
    [TestCase("sample.base", RuleValueType.Whole)]
    [TestCase("sample.base / 2.0", RuleValueType.Whole)]
    [TestCase("sample.base * 2", RuleValueType.Whole)]
    public void TryCheckFormula_AFixed64ThatNoWholeDivisionMade_SaysNothingAboutDivision(string text, RuleValueType expected)
    {
        var errors = ErrorsOf(text, expected);

        Assert.That(errors[0].Message, Does.Not.Contain("'//'"));
    }

    [Test]
    public void TryCheckFormula_TwoFaultsThatDoNotDependOnEachOther_ReportsBothInTheRulesOrder()
    {
        var errors = ErrorsOf("(1 + 1.5) * sqrt(sample.stok)");

        Assert.That(errors, Has.Length.EqualTo(2));
        AssertIs(errors[0], RuleTypeErrorKind.MixedOperands, 3);
        AssertIs(errors[1], RuleTypeErrorKind.UnknownName, 17);
    }

    // What holds a faulty part has no type to be checked with, so it reports nothing of its own.
    [TestCase("sqrt(sample.stok) + 1", RuleValueType.Whole, RuleTypeErrorKind.UnknownName, 5)]
    [TestCase("not (1 + true)", RuleValueType.Whole, RuleTypeErrorKind.OperatorNotForType, 7)]
    [TestCase("min(1 + 1.5, true)", RuleValueType.Bool, RuleTypeErrorKind.MixedOperands, 6)]
    [TestCase("1 + 1 + 1 + true + 1 + 1.5", RuleValueType.Bool, RuleTypeErrorKind.OperatorNotForType, 10)]
    public void TryCheckFormula_AFaultInsideARule_IsReportedOnceAndNothingThatFollowsFromIt(
        string text, RuleValueType expected, RuleTypeErrorKind kind, int offset)
    {
        var errors = ErrorsOf(text, expected);

        Assert.That(errors, Has.Length.EqualTo(1));
        AssertIs(errors[0], kind, offset);
    }

    // The epic's set is closed: a remainder operator and a string stop at the parser, a DMath member outside
    // the list and a long where a Fixed64 is needed stop at the checker.
    [TestCase("sample.stock % 2")]
    [TestCase("\"text\"")]
    [TestCase("scale(sample.stock, 1.5)")]
    [TestCase("sqrt(4)")]
    [TestCase("sample.base * 2")]
    public void ARuleOutsideTheEpicsSet_IsNeverAccepted(string text)
    {
        var accepted = RuleParser.TryParse(text, Start, out var tree, out _)
            && RuleChecker.TryCheckFormula(tree, RuleValueType.Fixed64, SampleValues.Catalogue, out _, out _);

        Assert.That(accepted, Is.False);
    }

    // The conversion of a number with a fraction is the exact decimal parser's, and what it cannot read is a
    // fault of the rule, at the literal: the sign included, because a minus before a number is its sign (T1).
    [TestCase("2147483648.0", 0, "no value this field can hold is that large")]
    [TestCase("1.5 + 99999999999999999999.5", 6, "no value this field can hold is that large")]
    [TestCase("-2147483648.5", 0, "no value this field can hold is that large")]
    public void TryCheckFormula_ANumberWithAFractionTheEngineCannotHold_IsAnErrorAtTheLiteralSayingWhy(
        string text, int offset, string why)
    {
        var error = OnlyErrorOf(text);

        AssertIs(error, RuleTypeErrorKind.NumberOutOfRange, offset);
        Assert.That(error.Message, Does.Contain(why));
    }

    [Test]
    public void TryCheckFormula_ANumberWithMoreDigitsThanTheParserReads_IsAnErrorAtTheLiteral()
    {
        var error = OnlyErrorOf("0." + new string('5', Core.NumberText.MaxDigits + 1));

        AssertIs(error, RuleTypeErrorKind.NumberOutOfRange, 0);
        Assert.That(error.Message, Does.Contain("at most 256 digits"));
    }

    private static RuleTypeError OnlyErrorOf(string text)
    {
        var errors = ErrorsOf(text);

        Assert.That(errors, Has.Length.EqualTo(1), () => $"'{text}' gave {errors.Length} errors");
        return errors[0];
    }

    // A rule with a fault of its own has no type, so the type asked for plays no part unless a test gives one.
    private static ImmutableArray<RuleTypeError> ErrorsOf(string text, RuleValueType expected = RuleValueType.Bool)
    {
        var accepted = RuleChecker.TryCheckFormula(Parse(text), expected, SampleValues.Catalogue, out var rule, out var errors);

        Assert.Multiple(() =>
        {
            Assert.That(accepted, Is.False, () => $"'{text}' was accepted");
            Assert.That(rule, Is.Null);
            Assert.That(errors, Is.Not.Empty);
        });
        return errors;
    }

    private static RuleSyntax Parse(string text)
    {
        var parsed = RuleParser.TryParse(text, Start, out var tree, out var error);

        Assert.That(parsed, Is.True, () => $"'{text}' did not parse: {error!.Message}");
        return tree!;
    }

    private static void AssertIs(RuleTypeError error, RuleTypeErrorKind kind, int offset)
    {
        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(kind), error.Message);
            Assert.That(error.Position, Is.EqualTo(Start with { Column = StartColumn + offset }), error.Message);
        });
    }
}
