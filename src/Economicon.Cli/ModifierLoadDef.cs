// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// The def type the <c>modifier-load</c> pack is written in: a list of modifiers and nothing else, which is
/// all that scenario's measurement needs a def to carry. Its modifiers change a value the module registers,
/// so they are the modifiers of a world's value and not of a field of this def.
/// </summary>
public sealed record ModifierLoadDef
{
    /// <summary>The modifiers the def puts on the registered value, in the order the file writes them.</summary>
    public required IReadOnlyList<RuleModifier> Modifiers { get; init; }
}
