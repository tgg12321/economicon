// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// A modifier as a content file writes it, before it is checked: the registered value it changes, how, by
/// what, and the optional condition that gates it. Each part is its own value in the file, with its own place.
/// </summary>
public sealed class RuleModifierSyntax
{
    public RuleModifierSyntax(
        string target, RulePosition targetPosition, RuleModifierKind kind, RulePosition kindPosition, RuleSyntax value)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(value);
        Target = target;
        TargetPosition = targetPosition;
        Kind = kind;
        KindPosition = kindPosition;
        Value = value;
    }

    /// <summary>The name of the registered value the modifier changes.</summary>
    public string Target { get; }

    public RulePosition TargetPosition { get; }

    public RuleModifierKind Kind { get; }

    public RulePosition KindPosition { get; }

    public RuleSyntax Value { get; }

    /// <summary>The modifier applies only where this gives <c>true</c>; null when it always applies.</summary>
    public RuleSyntax? When { get; init; }
}
