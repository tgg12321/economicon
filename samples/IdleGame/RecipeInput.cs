// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace IdleGame;

/// <summary>What one run of a recipe takes from the shared stock.</summary>
public sealed record RecipeInput
{
    /// <summary>The good taken.</summary>
    public required ContentRef Good { get; init; }

    /// <summary>How many units of it one run takes.</summary>
    public required long Count { get; init; }
}
