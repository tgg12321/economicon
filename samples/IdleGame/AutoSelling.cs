// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// The tick's own selling: every good whose auto-sell is on goes into the market for whatever stock the
/// game holds of it, in the order the load numbers the goods. The sale is the player's sale, down to the
/// validation, so an order can never earn coins a player asking for the same sale would be refused.
/// </summary>
internal sealed class AutoSelling(SellAction sell, TableStore orders, TableStore stock)
{
    /// <summary>Sells a tick's worth of every good that sells itself.</summary>
    internal void Sell(in SystemContext context)
    {
        for (var row = 0; row < orders.RowCount; row++)
        {
            if (orders.Read<long>(IdleModule.SellingEachTick)[row] == 0)
            {
                continue;
            }

            // Read a row at a time: the sale below writes the stock, so a span taken before the loop would
            // be a span over stock the last sale has already changed.
            var order = new Sale(row, stock.Read<long>(IdleModule.StockCount)[row]);
            if (sell.Validate(in context, in order).IsAccepted)
            {
                sell.Apply(in context, in order);
            }
        }
    }
}
