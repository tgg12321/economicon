// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// The audit a run of any length can be held to at its end: every unit of a good the game holds was made by
/// a workshop and has not been used by another or sold, and every coin it holds was earned by a sale and has
/// not been spent. A tick that moved stock or coins without saying where they came from breaks one of the
/// two sums.
/// </summary>
internal static class Books
{
    internal static void AssertTheRunAddsUp(IdleWorld game)
    {
        var earned = 0L;
        foreach (var (good, _) in game.Defs.AllOf<GoodDef>())
        {
            Assert.That(
                game.Stock(good),
                Is.EqualTo(game.Made(good) - game.Used(good) - game.Sold(good)),
                $"the units of '{good}' the game holds are not what it made less what it used and sold");
            earned += game.Earned(good);
        }

        Assert.That(
            game.Coins + game.Spent,
            Is.EqualTo(earned),
            "the coins the game holds and has spent are not what its sales earned");
    }
}
