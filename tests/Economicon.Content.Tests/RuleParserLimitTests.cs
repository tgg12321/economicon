// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Rule text is untrusted: a pack may hold anything. A rule at a limit still parses, and one past it is an
/// error that names the limit, never a stack overflow or a long wait.
/// </summary>
public class RuleParserLimitTests
{
    private const int StartColumn = 20;

    // The smallest stack Windows gives a thread, and half of what macOS gives one it did not start itself.
    private const int SmallStackBytes = 256 * 1024;

    private static readonly RulePosition Start = new("base", "defs/sample.json", 12, StartColumn);

    [Test]
    public void TryParse_ARuleOfExactlyTheLengthLimit_Parses()
    {
        // 512 ones and 511 plus signs: the longest chain the limit allows, and so the tallest tree.
        var text = string.Join('+', Enumerable.Repeat("1", 512)) + " ";

        var parsed = RuleParser.TryParse(text, Start, out var tree, out _);

        Assert.Multiple(() =>
        {
            Assert.That(text, Has.Length.EqualTo(RuleParser.MaxLength));
            Assert.That(parsed, Is.True);
            Assert.That(tree?.ToString(), Does.StartWith(new string('(', 511) + "1 + 1)"));
        });
    }

    [Test]
    public void TryParse_ARuleOneCharacterOverTheLengthLimit_IsAnErrorNamingTheLimit()
    {
        var text = new string(' ', RuleParser.MaxLength) + "1";

        var error = ErrorOf(text);

        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(RuleSyntaxErrorKind.TooLong));
            Assert.That(error.Position, Is.EqualTo(Start));
            Assert.That(error.Message, Does.Contain("1025").And.Contain("1024"));
        });
    }

    [TestCase("(", "1", ")")]
    [TestCase("-", "a", "")]
    [TestCase("not ", "a", "")]
    [TestCase("abs(", "1", ")")]
    [TestCase("-(", "a", ")", 16)]
    [TestCase("max(1, not ", "a", ")", 16)]
    public void TryParse_ARuleNestedExactlyToTheDepthLimit_Parses(
        string opening, string innermost, string closing, int repeats = RuleParser.MaxDepth)
    {
        var text = Nested(opening, innermost, closing, repeats);

        var parsed = RuleParser.TryParse(text, Start, out _, out var error);

        Assert.That(parsed, Is.True, () => $"{error!.Kind}: {error.Message}");
    }

    // The column is that of the opening one level too deep: the last of the repeats, which each case's own
    // text makes one more than the limit allows.
    [TestCase("(", "1", ")", 32)]
    [TestCase("-", "a", "", 32)]
    [TestCase("not ", "a", "", 128)]
    [TestCase("abs(", "1", ")", 131)]
    public void TryParse_ARuleNestedOneLevelPastTheDepthLimit_IsAnErrorNamingTheLimit(
        string opening, string innermost, string closing, int offset)
    {
        var text = Nested(opening, innermost, closing, RuleParser.MaxDepth + 1);

        var error = ErrorOf(text);

        Assert.Multiple(() =>
        {
            Assert.That(error.Kind, Is.EqualTo(RuleSyntaxErrorKind.TooDeep));
            Assert.That(error.Position, Is.EqualTo(Start with { Column = StartColumn + offset }));
            Assert.That(error.Message, Does.Contain("32"));
        });
    }

    [Test]
    public void TryParse_ManyGroupsSideBySide_AreNotNestingAndParse()
    {
        // 60 groups of three levels each, none inside another: a parser that never came back up a level
        // would count 180 levels here.
        var text = string.Join(" + ", Enumerable.Repeat("(-abs(1))", 60));

        var parsed = RuleParser.TryParse(text, Start, out _, out var error);

        Assert.That(parsed, Is.True, () => $"{error!.Kind}: {error.Message}");
    }

    [Test]
    public void TryParse_TheDeepestRuleTheLimitAllows_FitsInTheSmallestStackAThreadGets()
    {
        // Every level goes the whole way down the grammar: a call's argument is a whole rule again.
        var text = Nested("abs(", "1", ")", RuleParser.MaxDepth);
        var parsed = false;
        var thread = new Thread(() => parsed = RuleParser.TryParse(text, Start, out _, out _), SmallStackBytes);

        thread.Start();
        thread.Join();

        Assert.That(parsed, Is.True);
    }

    private static string Nested(string opening, string innermost, string closing, int repeats) =>
        string.Concat(Enumerable.Repeat(opening, repeats)) + innermost
        + string.Concat(Enumerable.Repeat(closing, repeats));

    private static RuleSyntaxError ErrorOf(string text)
    {
        var parsed = RuleParser.TryParse(text, Start, out var tree, out var error);

        Assert.That(parsed, Is.False, () => $"the text parsed as {tree}");
        return error!;
    }
}
