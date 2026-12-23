// SPDX-License-Identifier: AGPL-3.0-only

namespace IdleGame.Tests;

/// <summary>
/// The largest figures a run reached while it was watched: a restart clears the game's coins and stock away,
/// so what a long run's numbers came to is only known by looking every tick.
/// </summary>
internal sealed class Peaks(IdleWorld game)
{
    /// <summary>The most coins the game held at once.</summary>
    internal long Coins { get; private set; }

    /// <summary>The most units of one good the game held at once.</summary>
    internal long Stock { get; private set; }

    /// <summary>Takes in what the game holds now, before the next tick changes it.</summary>
    internal void Watch()
    {
        Coins = Math.Max(Coins, game.Coins);
        foreach (var (good, _) in game.Defs.AllOf<GoodDef>())
        {
            Stock = Math.Max(Stock, game.Stock(good));
        }
    }
}
