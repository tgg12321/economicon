// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace IdleGame;

/// <summary>
/// A kind of workshop that can be built, each running one recipe. The nth one of a kind costs
/// <see cref="CostBase"/> times <see cref="CostGrowth"/> to the power of n, and no more than
/// <see cref="MostOwned"/> of a kind may ever stand: that cap is what bounds the coins a run can earn.
/// </summary>
public sealed record WorkshopKindDef
{
    /// <summary>What it is called.</summary>
    public required string Label { get; init; }

    /// <summary>The recipe every workshop of this kind runs.</summary>
    public required ContentRef Recipe { get; init; }

    /// <summary>How many of them a new game starts with.</summary>
    public required long StartingCount { get; init; }

    /// <summary>What the first one of this kind costs.</summary>
    public required long CostBase { get; init; }

    /// <summary>What each one after it multiplies that cost by.</summary>
    public required Fixed64 CostGrowth { get; init; }

    /// <summary>The most of this kind that may ever stand at once.</summary>
    public required long MostOwned { get; init; }
}
