// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>A function call in a rule, such as <c>max(a, 0)</c>. Which functions exist is the type checker's.</summary>
public sealed class RuleCall : RuleSyntax
{
    internal RuleCall(RulePosition position, string function, ImmutableArray<RuleSyntax> arguments)
        : base(position)
    {
        Function = function;
        Arguments = arguments;
    }

    public string Function { get; }

    public ImmutableArray<RuleSyntax> Arguments { get; }

    public override string ToString() => $"{Function}({string.Join(", ", Arguments)})";
}
