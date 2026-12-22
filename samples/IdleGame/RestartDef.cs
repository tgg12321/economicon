// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace IdleGame;

/// <summary>
/// Starting over: once a run has earned what this asks for, the player may clear it away and begin again,
/// keeping a bonus that holds for that run and every run after it. What the bonus changes is written as
/// effects on the game's rule values, so a pack adds a restart of its own with no code at all, and the bonus
/// is laid once for every time the player has taken it.
/// </summary>
public sealed record RestartDef
{
    /// <summary>What it is called.</summary>
    public required string Label { get; init; }

    /// <summary>What the run has to have earned, over all its sales, before it may be started over.</summary>
    public required long Threshold { get; init; }

    /// <summary>What each time it was taken adds to the game's numbers.</summary>
    public required IReadOnlyList<RuleEffect> Effects { get; init; }
}
