// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Session.Tests;

/// <summary>
/// Hauls one more ton onto the stock and onto every cart each tick, and two at the tick its module names, so
/// a peer whose module names a tick holds another number in that store from that tick on. One cart is
/// spawned in the world's first tick, so the component has a row for a drift to show in.
/// </summary>
internal sealed class HaulingSystem(
    TableStore stock,
    Component<long> tons,
    Archetype cart,
    EntityQuery carts,
    long stockDriftsAt,
    long tonsDriftsAt) : ISystem
{
    private const long Drifted = 2;
    private const long Hauled = 1;

    public void Run(in SystemContext context)
    {
        stock.Write<long>(DriftModule.Column)[0] += context.Tick == stockDriftsAt ? Drifted : Hauled;
        var onACart = context.Tick == tonsDriftsAt ? Drifted : Hauled;
        foreach (var rows in carts)
        {
            var hauled = tons.Write(rows);
            for (var row = 0; row < hauled.Length; row++)
            {
                hauled[row] += onACart;
            }
        }

        if (context.Tick == 0)
        {
            context.Spawn(cart).Set(tons, Hauled);
        }
    }
}
