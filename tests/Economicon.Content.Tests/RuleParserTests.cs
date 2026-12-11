// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

public class RuleParserTests
{
    // A rule that starts at column 20 of line 12, so a position that was counted from the start of the text
    // and not from the start of the line shows up as a wrong column.
    private static readonly RulePosition Start = new("base", "defs/sample.json", 12, 20);

    [Test]
    public void TryParse_AWholeNumber_IsALongLiteralAtItsPosition()
    {
        var tree = Parse("  42");

        var literal = (RuleLongLiteral)tree;
        Assert.Multiple(() =>
        {
            Assert.That(literal.Value, Is.EqualTo(42L));
            Assert.That(literal.Position, Is.EqualTo(Start with { Column = 22 }));
        });
    }

    [TestCase("0", 0L)]
    [TestCase("007", 7L)]
    [TestCase("9223372036854775807", long.MaxValue)]
    [TestCase("-9223372036854775808", long.MinValue)]
    [TestCase("- 5", -5L)]
    public void TryParse_AWholeNumberInRange_HasItsValue(string text, long expected)
    {
        var tree = Parse(text);

        Assert.That(((RuleLongLiteral)tree).Value, Is.EqualTo(expected));
    }

    [TestCase("0.5", "0.5")]
    [TestCase("2.0", "2.0")]
    [TestCase("-1.25", "-1.25")]
    [TestCase("007.500", "007.500")]
    public void TryParse_ANumberWithAPoint_IsAFixedLiteralHeldAsItsText(string text, string expected)
    {
        var tree = Parse(text);

        Assert.That(((RuleFixedLiteral)tree).Text, Is.EqualTo(expected));
    }

    [TestCase("true", true)]
    [TestCase("false", false)]
    public void TryParse_TrueOrFalse_IsABoolLiteral(string text, bool expected)
    {
        var tree = Parse(text);

        Assert.That(((RuleBoolLiteral)tree).Value, Is.EqualTo(expected));
    }

    [TestCase("stock")]
    [TestCase("sample.stock")]
    [TestCase("sample.market.stock_2")]
    [TestCase("self.base")]
    [TestCase("_hidden.Value")]
    [TestCase("True")]
    [TestCase("android")]
    [TestCase("sample.not")]
    public void TryParse_AName_IsAReferenceToTheWholeDottedName(string name)
    {
        var tree = Parse(name);

        Assert.That(((RuleReference)tree).Name, Is.EqualTo(name));
    }

    [Test]
    public void TryParse_ANameBeforeAParenthesis_IsACallWithItsArgumentsInOrder()
    {
        var tree = Parse("clamp(a, 0, self.high)");

        var call = (RuleCall)tree;
        Assert.Multiple(() =>
        {
            Assert.That(call.Function, Is.EqualTo("clamp"));
            Assert.That(call.Position, Is.EqualTo(Start));
            Assert.That(call.Arguments.Select(argument => argument.ToString()), Is.EqualTo(["a", "0", "self.high"]));
            Assert.That(call.Arguments[2].Position, Is.EqualTo(Start with { Column = 32 }));
        });
    }

    [Test]
    public void TryParse_ACallWithNothingBetweenItsParentheses_HasNoArguments()
    {
        var tree = Parse("sqrt ( )");

        Assert.That(((RuleCall)tree).Arguments, Is.Empty);
    }

    [TestCase("a + b", RuleBinaryOperator.Add)]
    [TestCase("a - b", RuleBinaryOperator.Subtract)]
    [TestCase("a * b", RuleBinaryOperator.Multiply)]
    [TestCase("a / b", RuleBinaryOperator.Divide)]
    [TestCase("a // b", RuleBinaryOperator.FloorDivide)]
    [TestCase("a < b", RuleBinaryOperator.Less)]
    [TestCase("a <= b", RuleBinaryOperator.LessOrEqual)]
    [TestCase("a > b", RuleBinaryOperator.Greater)]
    [TestCase("a >= b", RuleBinaryOperator.GreaterOrEqual)]
    [TestCase("a == b", RuleBinaryOperator.Equal)]
    [TestCase("a != b", RuleBinaryOperator.NotEqual)]
    [TestCase("a and b", RuleBinaryOperator.And)]
    [TestCase("a or b", RuleBinaryOperator.Or)]
    public void TryParse_AnOperatorBetweenTwoValues_IsThatOperatorAtItsOwnPosition(
        string text, RuleBinaryOperator expected)
    {
        var tree = Parse(text);

        var binary = (RuleBinary)tree;
        Assert.Multiple(() =>
        {
            Assert.That(binary.Operator, Is.EqualTo(expected));
            Assert.That(binary.Position, Is.EqualTo(Start with { Column = 22 }));
            Assert.That(((RuleReference)binary.Left).Name, Is.EqualTo("a"));
            Assert.That(((RuleReference)binary.Right).Name, Is.EqualTo("b"));
        });
    }

    [TestCase("-a", RuleUnaryOperator.Negate)]
    [TestCase("not a", RuleUnaryOperator.Not)]
    public void TryParse_AnOperatorBeforeAValue_IsThatOperatorOnItsOperand(string text, RuleUnaryOperator expected)
    {
        var tree = Parse(text);

        var unary = (RuleUnary)tree;
        Assert.Multiple(() =>
        {
            Assert.That(unary.Operator, Is.EqualTo(expected));
            Assert.That(unary.Position, Is.EqualTo(Start));
            Assert.That(((RuleReference)unary.Operand).Name, Is.EqualTo("a"));
        });
    }

    // Every precedence level of the grammar and each level's associativity (work/m3-rules-compile/progress.md,
    // T1, "The grammar T3 implements"), loosest first. The expected text is the tree written back with every
    // operator's grouping in parentheses.
    [TestCase("a or b or c", "((a or b) or c)")]
    [TestCase("a or b and c", "(a or (b and c))")]
    [TestCase("a and b or c", "((a and b) or c)")]
    [TestCase("a and b and c", "((a and b) and c)")]
    [TestCase("not a and b", "((not a) and b)")]
    [TestCase("a and not b", "(a and (not b))")]
    [TestCase("not not a", "(not (not a))")]
    [TestCase("not x < y", "(not (x < y))")]
    [TestCase("a + 1 < b * 2", "((a + 1) < (b * 2))")]
    [TestCase("a == b and c != d", "((a == b) and (c != d))")]
    [TestCase("a <= b or c >= d", "((a <= b) or (c >= d))")]
    [TestCase("a - b - c", "((a - b) - c)")]
    [TestCase("a - b + c", "((a - b) + c)")]
    [TestCase("a + b * c", "(a + (b * c))")]
    [TestCase("a * b + c", "((a * b) + c)")]
    [TestCase("a / b * c", "((a / b) * c)")]
    [TestCase("a / b / c", "((a / b) / c)")]
    [TestCase("a // b * c", "((a // b) * c)")]
    [TestCase("a * b // c", "((a * b) // c)")]
    [TestCase("a + b // c", "(a + (b // c))")]
    [TestCase("a // b / c", "((a // b) / c)")]
    [TestCase("a / b // c", "((a / b) // c)")]
    [TestCase("-a * b", "((-a) * b)")]
    [TestCase("a - -b", "(a - (-b))")]
    [TestCase("a * -b", "(a * (-b))")]
    [TestCase("- -a", "(-(-a))")]
    [TestCase("-abs(x)", "(-abs(x))")]
    [TestCase("(a + b) * c", "((a + b) * c)")]
    [TestCase("a - (b - c)", "(a - (b - c))")]
    [TestCase("(a == b) == c", "((a == b) == c)")]
    [TestCase("a == (not b)", "(a == (not b))")]
    [TestCase("((a))", "a")]
    [TestCase("a - 1", "(a - 1)")]
    [TestCase("a -1", "(a - 1)")]
    [TestCase("a * -1", "(a * -1)")]
    [TestCase("-(1)", "(-(1))")]
    [TestCase("- -1", "(-(-1))")]
    [TestCase("-(2.5)", "(-(2.5))")]
    [TestCase("max(a + b, c * d) - 1", "(max((a + b), (c * d)) - 1)")]
    [TestCase("min(max(a, b), c)", "min(max(a, b), c)")]
    [TestCase(
        "sample.stock == 0 or sample.debt / sample.stock > 3",
        "((sample.stock == 0) or ((sample.debt / sample.stock) > 3))")]
    [TestCase(
        "self.base * (1.0 + sample.level_bonus) + sqrt(self.area)",
        "((self.base * (1.0 + sample.level_bonus)) + sqrt(self.area))")]
    [TestCase("\ta\t+\tb ", "(a + b)")]
    public void TryParse_AnExpression_GroupsItsOperatorsByPrecedenceAndAssociativity(string text, string grouped)
    {
        var tree = Parse(text);

        Assert.That(tree.ToString(), Is.EqualTo(grouped));
    }

    [Test]
    public void TryParse_NullText_Throws()
    {
        Assert.That(
            () => RuleParser.TryParse(null!, Start, out _, out _),
            Throws.ArgumentNullException);
    }

    [TestCase(0, 1)]
    [TestCase(1, 0)]
    [TestCase(1, int.MaxValue)]
    public void TryParse_AStartThatIsNotAPlaceInAFile_Throws(int line, int column)
    {
        Assert.That(
            () => RuleParser.TryParse("1", Start with { Line = line, Column = column }, out _, out _),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    private static RuleSyntax Parse(string text)
    {
        var parsed = RuleParser.TryParse(text, Start, out var tree, out var error);

        Assert.That(parsed, Is.True, () => $"'{text}' did not parse: {error!.Kind} at {error.Position}: {error.Message}");
        return tree!;
    }
}
