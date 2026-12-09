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

    public override string ToString() =>
        Operator == RuleUnaryOperator.Negate ? $"(-{Operand})" : $"(not {Operand})";
}
