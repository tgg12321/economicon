// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// The coins a run holds. What a purchase takes out is tallied as it goes, so the coins left are always the
/// sales of the run less what it bought with them, whichever purchase took them.
/// </summary>
internal static class Purse
{
    internal static void Spend(TableStore coins, long cost)
    {
        var purse = coins.Write<long>(IdleModule.CoinCount);
        purse[0] = DMath.Subtract(purse[0], cost);
        var spent = coins.Write<long>(IdleModule.CoinsSpent);
        spent[0] = DMath.Add(spent[0], cost);
    }
}
