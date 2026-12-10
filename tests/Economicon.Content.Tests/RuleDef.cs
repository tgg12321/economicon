// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content.Tests;

/// <summary>
/// A def type that carries rules, declared the way a game or a mod declares one: fields of the kinds a rule
/// can read, and one field of every kind of rule. Every rule field is optional, so a test file writes the one
/// rule it is about and nothing else.
/// </summary>
internal sealed record RuleDef
{
    /// <summary>A Fixed64 field, which a rule in this def reads as <c>self.base</c>.</summary>
    public required Fixed64 Base { get; init; }

    /// <summary>A whole-number field, read as <c>self.minimum</c>.</summary>
    public required long Minimum { get; init; }

    /// <summary>A true-or-false field, read as <c>self.closed</c>.</summary>
    public required bool Closed { get; init; }

    /// <summary>A field no rule can read: a rule that names it is a type error.</summary>
    public required string Label { get; init; }

    public StepFormula? Output { get; init; }

    public WholeFormula? Amount { get; init; }

    public RuleCondition? Active { get; init; }

    /// <summary>A list of formulas, so a rule may be an item of a list and not only a field of its own.</summary>
    public IReadOnlyList<WholeFormula>? Amounts { get; init; }

    public IReadOnlyList<RuleModifier>? Modifiers { get; init; }

    public IReadOnlyList<RuleEffect>? Effects { get; init; }
}
