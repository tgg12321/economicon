// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace IdleGame;

/// <summary>
/// One job a workshop does over and over: take each input from the shared stock, work for
/// <see cref="Ticks"/> ticks, then add the output to the stock. A recipe that names no inputs never waits.
/// </summary>
public sealed record RecipeDef
{
    /// <summary>What the job is called.</summary>
    public required string Label { get; init; }

    /// <summary>How many ticks one run of it takes, at least one.</summary>
    public required long Ticks { get; init; }

    /// <summary>The good one run adds to the stock.</summary>
    public required ContentRef Output { get; init; }

    /// <summary>How many units of it one run adds.</summary>
    public required long OutputCount { get; init; }

    /// <summary>What one run takes from the stock before it starts, which a def file may leave out.</summary>
    public IReadOnlyList<RecipeInput>? Inputs { get; init; }
}
