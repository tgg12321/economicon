// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// Writes both of the module's tables every tick and spawns one cart in each of the world's first
/// <paramref name="carts"/> ticks, so no store of the world holds what a world that has run no tick holds.
/// </summary>
internal sealed class TradingSystem(
    TableStore ledger, TableStore heights, Component<long> tons, Archetype cart, int carts) : ISystem
{
    public void Run(in SystemContext context)
    {
        var posted = ledger.Write<long>(TradeModule.Column);
        for (var row = 0; row < posted.Length; row++)
        {
            posted[row] = ((context.Tick + 1) * 100) + row;
        }

        var cells = heights.Write<long>(TradeModule.Column);
        for (var cell = 0; cell < cells.Length; cell++)
        {
            cells[cell] = context.Tick - cell;
        }

        if (context.Tick < carts)
        {
            context.Spawn(cart).Set(tons, (context.Tick + 1) * 10);
        }
    }
}
