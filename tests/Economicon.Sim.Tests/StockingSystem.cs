// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.Sim.Tests;

/// <summary>
/// A system that applies the effects a pack wrote on one registered value over every row of its store. The
/// rows it changes are the ones the world's rules hand it for that value, so the store's own check sees the
/// write and refuses it unless this system declared it. Its buffers are made when its module registers, so a
/// tick allocates nothing.
/// </summary>
internal sealed class StockingSystem : ISystem
{
    private readonly ValueEffects _effects;
    private readonly RuleScratch _scratch;
    private readonly EffectFailure[] _failures;
    private readonly int _target;
    private readonly int _rows;
    private readonly bool _stopOnFailure;

    // The world's own rule values, held as a field because Apply takes them by reference.
    private WorldRules _values;

    internal StockingSystem(
        WorldRules values, ValueEffects effects, int target, int rows, bool stopOnFailure = false)
    {
        _values = values;
        _effects = effects;
        _target = target;
        _rows = rows;
        _stopOnFailure = stopOnFailure;
        _scratch = new RuleScratch(effects);
        _failures = new EffectFailure[rows];
    }

    public void Run(in SystemContext context)
    {
        _effects.Apply(
            ref _values, firstRow: 0, _rows, _scratch, _values.Target(_target, firstRow: 0, _rows), _failures);
        var abandoned = _values.ReportAbandonedRows(in context, _effects, _failures.AsSpan(0, _rows));
        if (_stopOnFailure && abandoned > 0)
        {
            throw new InvalidOperationException(
                FormattableString.Invariant($"Stocking stops: {abandoned} rows were abandoned."));
        }
    }
}
