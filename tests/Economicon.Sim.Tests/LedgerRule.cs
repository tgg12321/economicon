// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// A rule about a ledger: every row of its tick column holds the same number, which is what
/// <see cref="LedgerSystem"/> leaves behind. It reads the whole column, as a rule over world state does, so
/// a test can see what the access check makes of a rule that declared the store and of one that did not.
/// With <paramref name="writes"/> it writes the column instead, which no rule may do.
/// </summary>
internal sealed class LedgerRule(TableStore ledger, bool writes = false) : IInvariant
{
    /// <summary>How many checks this rule has been asked for.</summary>
    internal int Checks { get; private set; }

    public void Check(in InvariantContext context)
    {
        Checks++;
        if (writes)
        {
            ledger.Write<long>(LedgerModule.TickColumn)[0] = context.Tick;
            return;
        }

        var ticks = ledger.Read<long>(LedgerModule.TickColumn);
        for (var row = 1; row < ticks.Length; row++)
        {
            if (ticks[row] != ticks[0])
            {
                context.Fail(
                    FormattableString.Invariant(
                        $"row {row} of the ledger holds {ticks[row]} where row 0 holds {ticks[0]}"));
                return;
            }
        }
    }
}
