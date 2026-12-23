// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace IdleGame;

/// <summary>
/// Something the player buys once, for good: it costs coins and then changes the numbers the game runs on
/// for as long as the run lasts. What it changes is written as effects on the game's rule values, so a pack
/// adds an upgrade of its own with no code at all.
/// </summary>
public sealed record UpgradeDef
{
    /// <summary>What it is called.</summary>
    public required string Label { get; init; }

    /// <summary>What buying it costs, once.</summary>
    public required long Cost { get; init; }

    /// <summary>What owning it does to the game's numbers.</summary>
    public required IReadOnlyList<RuleEffect> Effects { get; init; }
}
