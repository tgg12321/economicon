// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A system that applies a pack's effects on one registered value over every row of its store and reports
/// the rows an effect had to abandon. Its buffers are made when its module registers, so a tick allocates
/// nothing.
/// </summary>
internal sealed class SpoilageSystem : ISystem
{
    private readonly ValueEffects _effects;
    private readonly RuleScratch _scratch;
    private readonly EffectFailure[] _failures;
    private readonly int _target;
    private readonly int _rows;

    // The world's own rule values, held as a field because Apply takes them by reference.
    private WorldRules _values;

    internal SpoilageSystem(WorldRules values, ValueEffects effects, int target, int rows)
    {
        _values = values;
        _effects = effects;
        _target = target;
        _rows = rows;
        _scratch = new RuleScratch(effects);
        _failures = new EffectFailure[rows];
    }

    public void Run(in SystemContext context)
    {
        _effects.Apply(
            ref _values, firstRow: 0, _rows, _scratch, _values.Target(_target, firstRow: 0, _rows), _failures);
        _values.ReportAbandonedRows(in context, _effects, _failures.AsSpan(0, _rows));
    }
}
