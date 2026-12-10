// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// A rule lives in a JSON string, so its characters and its file's columns are the same thing only when the
/// string holds no escape. These check that a fault after an escape still points at the faulty character of
/// the file and not at the character's place in the resolved text (progress.md, T8).
/// </summary>
public class RuleColumnsTests
{
    private const int StartColumn = 20;

    private static readonly RulePosition Start = new("base", "defs/sample.json", 12, StartColumn);

    // '1 + %' with the 1 written as a six-column escape, so the '%' is character 4 of the rule and nine
    // columns past its first one.
    [Test]
    public void TryParse_AFaultAfterAnEscapeOfSixColumns_IsAtTheColumnOfTheFaultyCharacterInTheFile()
    {
        var text = "1 + %";
        var columns = RuleColumns.Of(Escaped("0031") + " + %", text.Length);

        Assert.That(RuleParser.TryParse(text, Start, columns, out _, out var error), Is.False);
        Assert.That(error!.Position, Is.EqualTo(Start with { Column = StartColumn + 9 }), error.Message);
    }

    [Test]
    public void TryParse_AFaultAfterAnEscapeOfTwoColumns_CountsBothOfThem()
    {
        var text = "1 \t %";
        var columns = RuleColumns.Of("1 " + Backslash + "t %", text.Length);

        Assert.That(RuleParser.TryParse(text, Start, columns, out _, out var error), Is.False);
        Assert.That(error!.Position, Is.EqualTo(Start with { Column = StartColumn + 5 }), error.Message);
    }

    [Test]
    public void TryParse_ARuleWithNoEscape_IsAtTheSameColumnAsItsCharacter()
    {
        var text = "1 + %";
        var columns = RuleColumns.Of(text, text.Length);

        Assert.That(RuleParser.TryParse(text, Start, columns, out _, out var error), Is.False);
        Assert.That(error!.Position, Is.EqualTo(Start with { Column = StartColumn + 4 }), error.Message);
    }

    // The rule ends where a value is expected: a fault one past the last character of the text.
    [Test]
    public void TryParse_ARuleThatEndsAfterAnEscape_IsAtTheColumnPastTheEscape()
    {
        var text = "1 +";
        var columns = RuleColumns.Of(Escaped("0031") + " +", text.Length);

        Assert.That(RuleParser.TryParse(text, Start, columns, out _, out var error), Is.False);
        Assert.That(error!.Position, Is.EqualTo(Start with { Column = StartColumn + 8 }), error.Message);
    }

    /// <summary>
    /// A backslash, written as its own code point so that nothing between this file and the compiler reads
    /// what follows it as an escape.
    /// </summary>
    private static string Backslash => ((char)92).ToString();

    /// <summary>A JSON escape of the character with this hexadecimal code.</summary>
    private static string Escaped(string hex) => Backslash + "u" + hex;
}
