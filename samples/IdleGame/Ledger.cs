// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// The stock of a run as the work may change it: no count moves without the tally beside it that says
/// whether a workshop made those units or used them, so what the game holds of a good can always be traced
/// back to the work that made it. Held as spans over the store for the length of one chunk's turn, which
/// costs a tick nothing.
/// </summary>
internal readonly ref struct Ledger(TableStore stock)
{
    private readonly Span<long> _count = stock.Write<long>(IdleModule.StockCount);
    private readonly Span<long> _made = stock.Write<long>(IdleModule.StockMade);
    private readonly Span<long> _used = stock.Write<long>(IdleModule.StockUsed);

    /// <summary>How many goods the run keeps stock of, which is one row each.</summary>
    internal int Rows => _count.Length;

    /// <summary>How many units of the good in <paramref name="row"/> the run holds.</summary>
    internal long Count(int row) => _count[row];

    /// <summary>Lands <paramref name="units"/> of the good in <paramref name="row"/> a workshop has made.</summary>
    internal void Make(int row, long units)
    {
        _count[row] = DMath.Add(_count[row], units);
        _made[row] = DMath.Add(_made[row], units);
    }

    /// <summary>Takes <paramref name="units"/> of the good in <paramref name="row"/> into a recipe.</summary>
    internal void Use(int row, long units)
    {
        _count[row] = DMath.Subtract(_count[row], units);
        _used[row] = DMath.Add(_used[row], units);
    }
}
