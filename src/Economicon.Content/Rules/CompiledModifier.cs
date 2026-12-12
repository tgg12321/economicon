// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// A modifier compiled: the registered value it changes, how, and the compiled rules for its value and its
/// gate. It never changes. Applying it to a world is the simulation's work.
/// </summary>
public sealed class CompiledModifier
{
    internal CompiledModifier(RuleValue target, RuleModifierKind kind, CompiledRule value, CompiledRule? when)
    {
        Target = target;
        Kind = kind;
        Value = value;
        When = when;
    }

    public RuleValue Target { get; }

    public RuleModifierKind Kind { get; }

    /// <summary>A rule of the target's type.</summary>
    public CompiledRule Value { get; }

    /// <summary>A <c>bool</c> rule, evaluated before <see cref="Value"/>; null when the modifier always applies.</summary>
    public CompiledRule? When { get; }
}
