// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// A system that writes the number of the tick after the one being run into every row of its ledger's first
/// column, so the ledger differs from a new one after the first tick and from itself after every tick.
/// </summary>
internal sealed class LedgerSystem(TableStore ledger) : ISystem
{
    public void Run(in SystemContext context)
    {
        var ticks = ledger.Write<long>(LedgerModule.TickColumn);
        for (var row = 0; row < ticks.Length; row++)
        {
            ticks[row] = context.Tick + 1;
        }
    }
}
