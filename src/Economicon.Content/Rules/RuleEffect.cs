// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// An effect as a def file wrote it: the same record as a modifier, with <c>set</c> and <c>add</c> for its
/// kinds and a target effects are allowed to change.
/// </summary>
public sealed record RuleEffect
{
    /// <summary>The name of the registered value this changes, written out and not as a formula.</summary>
    public required string Target { get; init; }

    /// <summary><c>set</c> or <c>add</c>. Checked when the content loads, so a mistake names its line.</summary>
    public required string Kind { get; init; }

    /// <summary>What to set it to, or how much to add, as a formula of the target's type.</summary>
    public required TargetFormula Value { get; init; }

    /// <summary>The effect runs only where this gives <c>true</c>; absent when it always runs.</summary>
    public RuleCondition? When { get; init; }
}
