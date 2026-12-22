// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace IdleGame;

/// <summary>
/// A good the game makes and sells. The three prices bound its market: a price never falls below the floor
/// or rises above the ceiling, whatever is sold or bought, which is what holds the coins a long run earns
/// inside a whole number.
/// </summary>
public sealed record GoodDef
{
    /// <summary>What it is called.</summary>
    public required string Label { get; init; }

    /// <summary>The lowest coins a unit of it ever sells for.</summary>
    public required Fixed64 FloorPrice { get; init; }

    /// <summary>The coins a unit sells for in an untouched market, which its price recovers towards.</summary>
    public required Fixed64 RestingPrice { get; init; }

    /// <summary>The most coins a unit of it ever sells for.</summary>
    public required Fixed64 CeilingPrice { get; init; }

    /// <summary>How much of the way back to the resting price it recovers each tick, from none to all.</summary>
    public required Fixed64 RecoveryRate { get; init; }

    /// <summary>The most a tick's drift moves its price, either way.</summary>
    public required Fixed64 DriftSize { get; init; }

    /// <summary>How far one unit sold pushes its price down.</summary>
    public required Fixed64 SaleImpact { get; init; }
}
