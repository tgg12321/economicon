// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// A modifier as a def file wrote it: a record whose parts are each their own value in the file, so each has
/// its own line for an error and a later pack can patch one of them without writing the others
/// (progress.md, T1).
/// </summary>
public sealed record RuleModifier
{
    /// <summary>The name of the registered value this changes, written out and not as a formula.</summary>
    public required string Target { get; init; }

    /// <summary><c>add</c> or <c>multiply</c>. Checked when the content loads, so a mistake names its line.</summary>
    public required string Kind { get; init; }

    /// <summary>How much, as a formula of the target's type.</summary>
    public required TargetFormula Value { get; init; }

    /// <summary>The modifier applies only where this gives <c>true</c>; absent when it always applies.</summary>
    public RuleCondition? When { get; init; }
}
