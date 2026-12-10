// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>An operator before its one operand: <c>-a</c> or <c>not a</c>.</summary>
public sealed class RuleUnary : RuleSyntax
{
    internal RuleUnary(RulePosition position, RuleUnaryOperator @operator, RuleSyntax operand)
        : base(position)
    {
        Operator = @operator;
        Operand = operand;
    }

    public RuleUnaryOperator Operator { get; }

    public RuleSyntax Operand { get; }

    // A minus straight before a number reads back as that number's sign, so a negated number keeps its own
    // parentheses: (-(5)) is this node, (-5) would be the literal.
    public override string ToString() => Operator switch
    {
        RuleUnaryOperator.Not => $"(not {Operand})",
        _ when Operand is RuleLongLiteral or RuleFixedLiteral => $"(-({Operand}))",
        _ => $"(-{Operand})",
    };
}
