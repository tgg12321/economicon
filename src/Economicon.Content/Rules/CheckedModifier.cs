// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>A modifier the type checker accepted: its target as registered, and its checked value and gate.</summary>
public sealed class CheckedModifier
{
    internal CheckedModifier(RuleValue target, RuleModifierKind kind, CheckedRule value, CheckedRule? when)
    {
        Target = target;
        Kind = kind;
        Value = value;
        When = when;
    }

    public RuleValue Target { get; }

    public RuleModifierKind Kind { get; }

    /// <summary>A rule of the target's type.</summary>
    public CheckedRule Value { get; }

    /// <summary>A <c>bool</c> rule, evaluated before <see cref="Value"/>; null when the modifier always applies.</summary>
    public CheckedRule? When { get; }
}
