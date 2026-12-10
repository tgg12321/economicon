// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// A number written in a rule with a point, such as <c>0.5</c> or <c>-2.0</c>: a <c>Fixed64</c>. It is held as
/// its text, sign included, because converting it is the exact decimal parser's work and not the rule
/// parser's.
/// </summary>
public sealed class RuleFixedLiteral : RuleSyntax
{
    internal RuleFixedLiteral(RulePosition position, string text)
        : base(position) => Text = text;

    /// <summary>The literal as written: an optional <c>-</c>, digits, a point, digits.</summary>
    public string Text { get; }

    public override string ToString() => Text;

    /// <summary>
    /// The number this literal names, read by the one exact decimal parser a def field's number goes through,
    /// so the same text in a rule and in a field is the same bits. False with the reason when no
    /// <c>Fixed64</c> holds it; the type checker is where that becomes a fault, so a rule that is compiled has
    /// already been converted once.
    /// </summary>
    internal bool TryConvert(out Fixed64 value, out NumberTextFault fault) =>
        NumberText.TryParseFixed64(WithoutLeadingZeros(Text), out value, out fault);

    /// <summary>
    /// A rule allows leading zeros and means nothing by them (progress.md, T1); the exact decimal parser
    /// refuses them, because a def file's own numbers are written without them. Only a literal that has them
    /// pays for a text of its own.
    /// </summary>
    private static string WithoutLeadingZeros(string text)
    {
        var digits = text.StartsWith('-') ? 1 : 0;
        var zeros = digits;
        while (zeros + 1 < text.Length && text[zeros] == '0' && text[zeros + 1] != '.')
        {
            zeros++;
        }

        return zeros == digits ? text : string.Concat(text.AsSpan(0, digits), text.AsSpan(zeros));
    }
}
