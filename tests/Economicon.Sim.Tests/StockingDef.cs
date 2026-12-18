// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.Sim.Tests;

/// <summary>
/// The def type the pricing pack writes its effects in: a list of effects and nothing else, which is all a
/// def needs to carry to change a value a module registered.
/// </summary>
internal sealed record StockingDef
{
    /// <summary>The effects the def puts on a registered value, in the order the file writes them.</summary>
    public required IReadOnlyList<RuleEffect> Effects { get; init; }
}
