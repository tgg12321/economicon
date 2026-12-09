// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// One node of a parsed rule's syntax tree: a literal, a reference, a function call or an operator with its
/// operands. Its text form is the rule written back with every operator's grouping in parentheses.
/// </summary>
public abstract class RuleSyntax
{
    private protected RuleSyntax(RulePosition position) => Position = position;

    /// <summary>
    /// Where the node is in its content file: a literal's or a reference's first character, a call's function
    /// name, an operator's own symbol or word.
    /// </summary>
    public RulePosition Position { get; }

    public abstract override string ToString();

    /// <summary>What a node is applied to, in the order it is evaluated; nothing for a literal or a reference.</summary>
    internal static ImmutableArray<RuleSyntax> OperandsOf(RuleSyntax node) => node switch
    {
        RuleUnary unary => [unary.Operand],
        RuleBinary binary => [binary.Left, binary.Right],
        RuleCall call => call.Arguments,
        _ => [],
    };
}
