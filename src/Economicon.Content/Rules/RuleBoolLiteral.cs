// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary><c>true</c> or <c>false</c> written in a rule.</summary>
public sealed class RuleBoolLiteral : RuleSyntax
{
    internal RuleBoolLiteral(RulePosition position, bool value)
        : base(position) => Value = value;

    public bool Value { get; }

    public override string ToString() => Value ? "true" : "false";
}
