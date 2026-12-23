// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// Selling stock into the market: the coins the game is paid at the good's price of the moment, the stock
/// that leaves it, and the tally of what each good has sold over the run. Validation is here rather than in
/// whatever asked for the sale, so a player, a mod and the game's own auto-sell are all held to it.
/// </summary>
internal sealed class SellAction(Market market, TableStore stock, TableStore coins, TableStore sales)
    : IAction<Sale>
{
    private readonly ActionVerdict _noSuchGood = ActionVerdict.RejectedBecause(IdleModule.NoSuchGood);
    private readonly ActionVerdict _noUnits = ActionVerdict.RejectedBecause(IdleModule.NoUnitsSold);
    private readonly ActionVerdict _notInStock = ActionVerdict.RejectedBecause(IdleModule.NotInStock);

    public ActionVerdict Validate(in SystemContext context, in Sale input)
    {
        if (input.Good < 0 || input.Good >= stock.RowCount)
        {
            return _noSuchGood;
        }

        if (input.Count < 1)
        {
            return _noUnits;
        }

        return input.Count <= stock.Read<long>(IdleModule.StockCount)[input.Good]
            ? ActionVerdict.Accepted
            : _notInStock;
    }

    public void Apply(in SystemContext context, in Sale input)
    {
        var earned = market.Sell(input.Good, input.Count);
        var counts = stock.Write<long>(IdleModule.StockCount);
        counts[input.Good] = DMath.Subtract(counts[input.Good], input.Count);
        var purse = coins.Write<long>(IdleModule.CoinCount);
        purse[0] = DMath.Add(purse[0], earned);
        var sold = sales.Write<long>(IdleModule.SoldCount);
        sold[input.Good] = DMath.Add(sold[input.Good], input.Count);
        var takings = sales.Write<long>(IdleModule.EarnedCoins);
        takings[input.Good] = DMath.Add(takings[input.Good], earned);
    }
}
