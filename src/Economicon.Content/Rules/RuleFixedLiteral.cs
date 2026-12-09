// SPDX-License-Identifier: AGPL-3.0-only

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
}
