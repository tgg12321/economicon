// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

public class RuleCheckerTests
{
    // Half the smallest stack a thread is given on the platforms the engine runs on: whatever loads content
    // and calls the checker has frames of its own. A checker that walks the tallest rule by recursion
    // overflows it in a Debug build.
    private const int SmallStackBytes = 128 * 1024;

    private static readonly RulePosition Start = new("base", "defs/sample.json", 12, 20);

    [TestCase("42", RuleValueType.Whole)]
    [TestCase("-7", RuleValueType.Whole)]
    [TestCase("2.0", RuleValueType.Fixed64)]
    [TestCase("-0.5", RuleValueType.Fixed64)]
    [TestCase("true", RuleValueType.Bool)]
    [TestCase("false", RuleValueType.Bool)]
    public void TryCheckFormula_ALiteral_HasTheTypeItsFormGives(string text, RuleValueType expected)
    {
        var rule = Check(text, expected);

        Assert.That(rule.Type, Is.EqualTo(expected));
    }

    [TestCase("sample.base", RuleValueType.Fixed64)]
    [TestCase("sample.stock", RuleValueType.Whole)]
    [TestCase("sample.closed", RuleValueType.Bool)]
    [TestCase("min", RuleValueType.Whole)]
    public void TryCheckFormula_AReadableValue_HasTheTypeItWasRegisteredWith(string text, RuleValueType expected)
    {
        var rule = Check(text, expected);

        Assert.That(rule.Type, Is.EqualTo(expected));
    }

    [TestCase("sample.stock + 2", RuleValueType.Whole)]
    [TestCase("sample.stock - 2", RuleValueType.Whole)]
    [TestCase("sample.stock * 2", RuleValueType.Whole)]
    [TestCase("sample.stock / 2", RuleValueType.Fixed64)]
    [TestCase("sample.stock // 2", RuleValueType.Whole)]
    [TestCase("-sample.stock", RuleValueType.Whole)]
    [TestCase("sample.base + 2.0", RuleValueType.Fixed64)]
    [TestCase("sample.base - 2.0", RuleValueType.Fixed64)]
    [TestCase("sample.base * 2.0", RuleValueType.Fixed64)]
    [TestCase("sample.base / 2.0", RuleValueType.Fixed64)]
    [TestCase("sample.base // 2.0", RuleValueType.Fixed64)]
    [TestCase("round(sample.stock / 2)", RuleValueType.Whole)]
    [TestCase("-sample.base", RuleValueType.Fixed64)]
    [TestCase("sample.stock < 2", RuleValueType.Bool)]
    [TestCase("sample.stock <= 2", RuleValueType.Bool)]
    [TestCase("sample.stock > 2", RuleValueType.Bool)]
    [TestCase("sample.stock >= 2", RuleValueType.Bool)]
    [TestCase("sample.base < 2.0", RuleValueType.Bool)]
    [TestCase("sample.base <= 2.0", RuleValueType.Bool)]
    [TestCase("sample.base > 2.0", RuleValueType.Bool)]
    [TestCase("sample.base >= 2.0", RuleValueType.Bool)]
    [TestCase("sample.stock == 2", RuleValueType.Bool)]
    [TestCase("sample.stock != 2", RuleValueType.Bool)]
    [TestCase("sample.base == 2.0", RuleValueType.Bool)]
    [TestCase("sample.base != 2.0", RuleValueType.Bool)]
    [TestCase("sample.closed == true", RuleValueType.Bool)]
    [TestCase("sample.closed != true", RuleValueType.Bool)]
    [TestCase("sample.closed and true", RuleValueType.Bool)]
    [TestCase("sample.closed or true", RuleValueType.Bool)]
    [TestCase("not sample.closed", RuleValueType.Bool)]
    public void TryCheckFormula_AnOperatorOnTheTypesItTakes_GivesItsResultType(string text, RuleValueType expected)
    {
        var rule = Check(text, expected);

        Assert.That(rule.Type, Is.EqualTo(expected));
    }

    // The DMath overloads on main for the epic's list, each with its shipped result type (Sign's int is a long).
    [TestCase("abs(sample.stock)", RuleValueType.Whole)]
    [TestCase("abs(sample.base)", RuleValueType.Fixed64)]
    [TestCase("sign(sample.stock)", RuleValueType.Whole)]
    [TestCase("sign(sample.base)", RuleValueType.Whole)]
    [TestCase("min(sample.stock, 2)", RuleValueType.Whole)]
    [TestCase("min(sample.base, 2.0)", RuleValueType.Fixed64)]
    [TestCase("max(sample.stock, 2)", RuleValueType.Whole)]
    [TestCase("max(sample.base, 2.0)", RuleValueType.Fixed64)]
    [TestCase("clamp(sample.stock, 0, 9)", RuleValueType.Whole)]
    [TestCase("clamp(sample.base, 0.0, 9.0)", RuleValueType.Fixed64)]
    [TestCase("floor(sample.base)", RuleValueType.Whole)]
    [TestCase("ceiling(sample.base)", RuleValueType.Whole)]
    [TestCase("round(sample.base)", RuleValueType.Whole)]
    [TestCase("truncate(sample.base)", RuleValueType.Whole)]
    [TestCase("sqrt(sample.base)", RuleValueType.Fixed64)]
    [TestCase("exp(sample.base)", RuleValueType.Fixed64)]
    [TestCase("log(sample.base)", RuleValueType.Fixed64)]
    [TestCase("pow(sample.base, 2.0)", RuleValueType.Fixed64)]
    public void TryCheckFormula_EachFunctionOverload_IsAcceptedWithItsResultType(string text, RuleValueType expected)
    {
        var rule = Check(text, expected);

        Assert.That(rule.Type, Is.EqualTo(expected));
    }

    [Test]
    public void TryCheckFormula_AValueNamedLikeAFunction_IsTheValueUnlessAParenthesisFollows()
    {
        var rule = Check("min + min(min, 2)", RuleValueType.Whole);

        Assert.That(rule.Type, Is.EqualTo(RuleValueType.Whole));
    }

    [Test]
    public void TryCheckFormula_AnAcceptedRule_KeepsItsTreeAndGivesNoErrors()
    {
        var tree = Parse("sample.base * (1.0 + sample.level_bonus) + sqrt(sample.area)");

        var accepted = RuleChecker.TryCheckFormula(
            tree, RuleValueType.Fixed64, SampleValues.Catalogue, out var rule, out var errors);

        Assert.Multiple(() =>
        {
            Assert.That(accepted, Is.True);
            Assert.That(rule!.Syntax, Is.SameAs(tree));
            Assert.That(errors, Is.Empty);
        });
    }

    [Test]
    public void TryCheckCondition_ABoolRule_IsAccepted()
    {
        var tree = Parse("sample.stock >= sample.minimum and not sample.closed");

        var accepted = RuleChecker.TryCheckCondition(tree, SampleValues.Catalogue, out var rule, out var errors);

        Assert.Multiple(() =>
        {
            Assert.That(accepted, Is.True, () => Describe(errors));
            Assert.That(rule!.Type, Is.EqualTo(RuleValueType.Bool));
        });
    }

    [Test]
    public void TypeOf_EveryNodeOfAnAcceptedRule_IsItsOwnType()
    {
        var and = (RuleBinary)Parse("floor(sample.base * 2.0) >= sample.minimum and not sample.closed");
        var comparison = (RuleBinary)and.Left;
        var floor = (RuleCall)comparison.Left;
        var product = (RuleBinary)floor.Arguments[0];
        var not = (RuleUnary)and.Right;

        RuleChecker.TryCheckCondition(and, SampleValues.Catalogue, out var rule, out _);

        Assert.Multiple(() =>
        {
            Assert.That(rule!.TypeOf(and), Is.EqualTo(RuleValueType.Bool));
            Assert.That(rule.TypeOf(comparison), Is.EqualTo(RuleValueType.Bool));
            Assert.That(rule.TypeOf(floor), Is.EqualTo(RuleValueType.Whole));
            Assert.That(rule.TypeOf(product), Is.EqualTo(RuleValueType.Fixed64));
            Assert.That(rule.TypeOf(product.Left), Is.EqualTo(RuleValueType.Fixed64));
            Assert.That(rule.TypeOf(product.Right), Is.EqualTo(RuleValueType.Fixed64));
            Assert.That(rule.TypeOf(comparison.Right), Is.EqualTo(RuleValueType.Whole));
            Assert.That(rule.TypeOf(not), Is.EqualTo(RuleValueType.Bool));
            Assert.That(rule.TypeOf(not.Operand), Is.EqualTo(RuleValueType.Bool));
        });
    }

    [Test]
    public void TypeOf_ANodeOfAnotherRule_IsRefused()
    {
        var rule = Check("sample.stock + 1", RuleValueType.Whole);
        var stranger = Parse("sample.stock + 1");

        Assert.That(() => rule.TypeOf(stranger), Throws.ArgumentException);
    }

    [Test]
    public void TryCheckFormula_TheTallestTreeTheParserAllows_FitsInTheSmallestStackAThreadGets()
    {
        // 512 operands joined by one operator are as many as the length limit lets in, and give a tree 512
        // nodes tall, leaning left: far taller than the deepest nesting the parser allows.
        var tree = Parse(string.Join("+", Enumerable.Repeat("1", RuleParser.MaxLength / 2)));
        var accepted = false;
        var thread = new Thread(
            () => accepted = RuleChecker.TryCheckFormula(tree, RuleValueType.Whole, SampleValues.Catalogue, out _, out _),
            SmallStackBytes);

        thread.Start();
        thread.Join();

        Assert.That(accepted, Is.True);
    }

    [Test]
    public void TryCheckCondition_TheDeepestRuleTheParserAllows_FitsInTheSmallestStackAThreadGets()
    {
        // Each level is a group on the right-hand side of all five kinds of operator, the longest way down
        // the tree a level of nesting can be. A group is a bool here, so the innermost '*' is a fault, and
        // the checker must still come back with it.
        var text = string.Concat(Enumerable.Repeat("true or true and 1 < 1 + 1 * (", RuleParser.MaxDepth))
            + "true" + new string(')', RuleParser.MaxDepth);
        var tree = Parse(text);
        var errors = 0;
        var thread = new Thread(
            () =>
            {
                RuleChecker.TryCheckCondition(tree, SampleValues.Catalogue, out _, out var found);
                errors = found.Length;
            },
            SmallStackBytes);

        thread.Start();
        thread.Join();

        Assert.That(errors, Is.EqualTo(1));
    }

    private static CheckedRule Check(string text, RuleValueType expected)
    {
        var accepted = RuleChecker.TryCheckFormula(
            Parse(text), expected, SampleValues.Catalogue, out var rule, out var errors);

        Assert.That(accepted, Is.True, () => $"'{text}' was refused: {Describe(errors)}");
        return rule!;
    }

    private static RuleSyntax Parse(string text)
    {
        var parsed = RuleParser.TryParse(text, Start, out var tree, out var error);

        Assert.That(parsed, Is.True, () => $"'{text}' did not parse: {error!.Message}");
        return tree!;
    }

    private static string Describe(IEnumerable<RuleTypeError> errors) =>
        string.Join("; ", errors.Select(error => $"{error.Kind} at column {error.Position.Column}: {error.Message}"));
}
