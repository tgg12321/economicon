// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>An operator between its two operands, such as <c>a + b</c> or <c>a and b</c>.</summary>
public sealed class RuleBinary : RuleSyntax
{
    internal RuleBinary(RulePosition position, RuleBinaryOperator @operator, RuleSyntax left, RuleSyntax right)
        : base(position)
    {
        Operator = @operator;
        Left = left;
        Right = right;
    }

    public RuleBinaryOperator Operator { get; }

    public RuleSyntax Left { get; }

    public RuleSyntax Right { get; }

    public override string ToString() => $"({Left} {Symbol(Operator)} {Right})";

    internal static string Symbol(RuleBinaryOperator @operator) => @operator switch
    {
        RuleBinaryOperator.Add => "+",
        RuleBinaryOperator.Subtract => "-",
        RuleBinaryOperator.Multiply => "*",
        RuleBinaryOperator.Divide => "/",
        RuleBinaryOperator.FloorDivide => "//",
        RuleBinaryOperator.Less => "<",
        RuleBinaryOperator.LessOrEqual => "<=",
        RuleBinaryOperator.Greater => ">",
        RuleBinaryOperator.GreaterOrEqual => ">=",
        RuleBinaryOperator.Equal => "==",
        RuleBinaryOperator.NotEqual => "!=",
        RuleBinaryOperator.And => "and",
        _ => "or",
    };
}
