// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// The state of the desync demo and what its tick does to it: a ledger of a few rows and as many entities
/// with a stock, each of which the tick raises by a step of its own, and the plant that puts one difference
/// in one of them. The tick reads nothing it wrote in an earlier tick other than to raise it by its own
/// fixed step, so a planted value never reaches another field and the two runs differ in that one field for
/// the rest of the run. It reaches the entities only through the public API, as a mod does;
/// <see cref="DesyncDemoModule"/> is what a host registers.
/// </summary>
internal sealed class DesyncDemo
{
    private readonly TableStore _ledger;
    private readonly Component<long> _stock;
    private readonly Archetype _holder;
    private readonly EntityQuery _every;

    /// <summary>
    /// Registers the demo's ledger, stock, archetype and query with the world being built, and keeps what it
    /// is handed for that world: a module registers one demo per world it is built into.
    /// </summary>
    internal DesyncDemo(ModuleBuilder builder)
    {
        _ledger = builder.AddTableStore(
            DesyncDemoModule.LedgerId, DesyncDemoModule.LedgerRows, typeof(long));
        _stock = builder.AddComponent<long>(DesyncDemoModule.StockId);
        _holder = builder.AddArchetype(_stock);
        _every = builder.AddQuery(_stock);
    }

    /// <summary>What the ledger's row at <paramref name="row"/> holds now.</summary>
    internal long LedgerAt(int row) => _ledger.Read<long>(DesyncDemoModule.LedgerColumn)[row];

    /// <summary>What the stock of the entity at <paramref name="entity"/> in entity order holds now.</summary>
    internal long StockAt(int entity)
    {
        foreach (var table in _every)
        {
            return _stock.Read(table)[entity];
        }

        return 0;
    }

    /// <summary>
    /// The tick's own work: the world's first tick spawns the entities, and every tick raises each ledger row
    /// and each stock by its own step. The steps differ from row to row so that a difference in one of them
    /// is a difference a reader can tell from a difference in another.
    /// </summary>
    internal void Advance(in SystemContext context)
    {
        if (context.Tick == 0)
        {
            Fill(in context);
        }

        var rows = _ledger.Write<long>(DesyncDemoModule.LedgerColumn);
        for (var row = 0; row < rows.Length; row++)
        {
            rows[row] += row + 1;
        }

        foreach (var table in _every)
        {
            var stocks = _stock.Write(table);
            for (var stock = 0; stock < stocks.Length; stock++)
            {
                stocks[stock]++;
            }
        }
    }

    /// <summary>
    /// Plants the difference a command named: one more in the ledger's planted row, one more in the planted
    /// entity's stock, or nothing at all.
    /// </summary>
    internal void Plant(int plants)
    {
        if (plants == DesyncDemoModule.PlantsInTheLedger)
        {
            _ledger.Write<long>(DesyncDemoModule.LedgerColumn)[DesyncDemoModule.PlantedRow] +=
                DesyncDemoModule.PlantedAmount;
        }
        else if (plants == DesyncDemoModule.PlantsInAStock)
        {
            PlantInAStock();
        }
    }

    // The demo registers one archetype, so the entities of the query are one table and the first it gives is
    // that table. Nothing reaches here before the world's first tick has spawned them.
    private void PlantInAStock()
    {
        foreach (var table in _every)
        {
            _stock.Write(table)[DesyncDemoModule.PlantedEntity] += DesyncDemoModule.PlantedAmount;
            return;
        }
    }

    // One entity per ledger row, each starting at its own place in entity order, so a stock reads as its own
    // number from the world's first tick on.
    private void Fill(in SystemContext context)
    {
        for (var entity = 0; entity < DesyncDemoModule.Entities; entity++)
        {
            var spawned = context.Spawn(_holder);
            spawned.Set(_stock, entity);
        }
    }
}
