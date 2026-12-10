// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace TestMod;

/// <summary>
/// The stand-in mod's entities: a bench of orders, each an entity carrying the mod's own
/// <see cref="Order"/> component, which places new orders and takes finished ones off through the world's
/// command buffer. It reaches the entities through Economicon.Sim's public API alone, as a mod does;
/// <see cref="OrdersModule"/> is what puts it in a world.
/// </summary>
internal sealed class Workbench
{
    private readonly Component<Order> _order;

    // The one set of components an order has, and the query over the entities that have it.
    private readonly Archetype _ordered;
    private readonly EntityQuery _onTheBench;

    /// <summary>
    /// Registers the mod's component, the archetype of an order and the query over the bench with the world
    /// being built, and keeps what it is handed for that world: a module registers one bench per world.
    /// </summary>
    internal Workbench(ModuleBuilder builder)
    {
        _order = builder.AddComponent<Order>(OrdersModule.OrderId);
        _ordered = builder.AddArchetype(_order);
        _onTheBench = builder.AddQuery(_order);
    }

    /// <summary>
    /// Takes the orders placed <see cref="OrdersModule.TicksAnOrderTakes"/> ticks ago off the bench and
    /// places <see cref="OrdersModule.OrdersPerTick"/> new ones. Both are recorded, not done: nothing on the
    /// bench changes until the world applies the tick's structural changes.
    /// </summary>
    internal void RunTick(in SystemContext context)
    {
        RecordTheFinished(in context);
        RecordThePlaced(in context);
    }

    // The bench's rows are in ascending entity ID order, and this walks them from the last back, so the
    // removals are recorded in descending entity ID order. The world applies them in ascending order
    // whatever order a system recorded them in, which is what the IDs the next orders are placed on show.
    private void RecordTheFinished(in SystemContext context)
    {
        var finished = context.Tick - OrdersModule.TicksAnOrderTakes;
        foreach (var rows in _onTheBench)
        {
            var ids = rows.Ids;
            var orders = _order.Read(rows);
            for (var row = ids.Length - 1; row >= 0; row--)
            {
                if (orders[row].PlacedOnTick == finished)
                {
                    context.Remove(ids[row]);
                }
            }
        }
    }

    // Every order of a tick asks for one widget more than the order before it, and carries the tick it was
    // placed on, so no two orders and no two ticks leave the bench holding the same values.
    private void RecordThePlaced(in SystemContext context)
    {
        var tick = context.Tick;
        for (var order = 0; order < OrdersModule.OrdersPerTick; order++)
        {
            var placed = context.Spawn(_ordered);
            placed.Set(_order, new Order(tick + order + 1, tick));
        }
    }
}
