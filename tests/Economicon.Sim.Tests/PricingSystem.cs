// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A system that evaluates one compiled rule over every row of its store and writes each row's result into a
/// column of that same store. Its buffers are made once, when its module registers, so a tick allocates
/// nothing: the results go straight into the column's own memory.
/// </summary>
internal sealed class PricingSystem : ISystem
{
    private readonly CompiledRule _rule;
    private readonly TableStore _goods;
    private readonly long[] _scratch;
    private readonly int[] _failures;

    // The world's own rule values, held as a field because Evaluate takes them by reference.
    private WorldRules _values;

    internal PricingSystem(WorldRules values, CompiledRule rule, TableStore goods)
    {
        _values = values;
        _rule = rule;
        _goods = goods;
        _scratch = new long[rule.ScratchLength];
        _failures = new int[goods.RowCount];
    }

    public void Run(in SystemContext context)
    {
        var prices = MemoryMarshal.Cast<Fixed64, long>(_goods.Write<Fixed64>(PricingModule.PriceColumn));
        _rule.Evaluate(ref _values, firstRow: 0, _goods.RowCount, _scratch, prices, _failures);
    }
}
