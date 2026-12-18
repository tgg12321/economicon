// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace SampleBasePack;

/// <summary>
/// Runs the load's rules over the pack's store, once a tick and in one order: each thing's own formula into
/// its own row, then every modifier the load writes on the rate combined into the adjusted column, then every
/// effect the load writes on the stock applied to it. The formulas belong to the defs this pack names; the
/// modifiers and the effects are the whole load's, so a pack over this one reaches the same three columns
/// without this code knowing what it is called.
/// </summary>
internal sealed class SampleRating : ISystem
{
    private readonly TableStore _things;
    private readonly CompiledRule?[] _formulas;
    private readonly ValueModifiers _rateModifiers;
    private readonly ValueEffects _stockEffects;
    private readonly RuleScratch _modifierScratch;
    private readonly RuleScratch _effectScratch;
    private readonly long[] _formulaScratch;
    private readonly int[] _formulaFailures;
    private readonly ModifierFailure[] _modifierFailures;
    private readonly EffectFailure[] _effectFailures;
    private readonly int _rateNumber;
    private readonly int _stockNumber;

    // Held as a field, not asked for each tick: evaluating takes the values by reference, so the system must
    // own the one its world gave it.
    private WorldRules _values;

    internal SampleRating(WorldRules values, TableStore things, CompiledRule?[] formulas)
    {
        _values = values;
        _things = things;
        _formulas = formulas;
        _rateModifiers = values.Compiled.ModifiersOf(SampleModule.Rate);
        _stockEffects = values.Compiled.EffectsOn(SampleModule.Stock);
        _modifierScratch = new RuleScratch(_rateModifiers);
        _effectScratch = new RuleScratch(_stockEffects);
        _formulaScratch = new long[LongestOf(formulas)];
        _formulaFailures = new int[things.RowCount];
        _modifierFailures = new ModifierFailure[things.RowCount];
        _effectFailures = new EffectFailure[things.RowCount];
        _rateNumber = NumberOf(values, SampleModule.Rate);
        _stockNumber = NumberOf(values, SampleModule.Stock);
    }

    public void Run(in SystemContext context)
    {
        EvaluateEachFormula(in context);
        CombineTheModifiersOnTheRate(in context);
        ApplyTheEffectsOnTheStock(in context);
    }

    private static int LongestOf(CompiledRule?[] formulas)
    {
        var longest = 0;
        foreach (var formula in formulas)
        {
            if (formula is not null && formula.ScratchLength > longest)
            {
                longest = formula.ScratchLength;
            }
        }

        return longest;
    }

    private static int NumberOf(WorldRules values, string value)
    {
        if (!values.Compiled.Values.TryNumberOf(value, out var number))
        {
            throw new InvalidOperationException($"The value '{value}' is not registered with this world's rules.");
        }

        return number;
    }

    // A formula is written on one def, so it is evaluated over that def's own row and no other: a row whose
    // def writes none keeps what the column held.
    private void EvaluateEachFormula(in SystemContext context)
    {
        var output = MemoryMarshal.Cast<Fixed64, long>(_things.Write<Fixed64>(SampleModule.OutputColumn));
        for (var row = 0; row < _formulas.Length; row++)
        {
            if (_formulas[row] is not { } formula)
            {
                continue;
            }

            formula.Evaluate(
                ref _values, row, count: 1, _formulaScratch, output.Slice(row, 1), _formulaFailures.AsSpan(row, 1));
            if (_formulaFailures[row] != 0)
            {
                var failure = formula.FailureOf(_formulaFailures[row]);
                _values.ReportAbandonedRows(in context, in failure, rows: 1);
            }
        }
    }

    private void CombineTheModifiersOnTheRate(in SystemContext context)
    {
        var rows = _things.RowCount;
        var adjusted = MemoryMarshal.Cast<Fixed64, long>(_things.Write<Fixed64>(SampleModule.AdjustedColumn));
        _rateModifiers.Combine(
            ref _values,
            firstRow: 0,
            rows,
            _values.Column(_rateNumber, firstRow: 0, rows),
            _modifierScratch,
            adjusted,
            _modifierFailures);
        ReportTheModifiersThatFailed(in context, rows);
    }

    // There is no report of a span of modifier failures, so each abandoned row is reported on its own: a mod
    // may write a modifier that fails on one row and not another, and the run's output must name it.
    private void ReportTheModifiersThatFailed(in SystemContext context, int rows)
    {
        for (var row = 0; row < rows; row++)
        {
            if (_modifierFailures[row].Modifier != 0)
            {
                var failure = _rateModifiers.FailureOf(_modifierFailures[row]);
                _values.ReportAbandonedRows(in context, in failure, rows: 1);
            }
        }
    }

    private void ApplyTheEffectsOnTheStock(in SystemContext context)
    {
        var rows = _things.RowCount;
        _stockEffects.Apply(
            ref _values,
            firstRow: 0,
            rows,
            _effectScratch,
            _values.Target(_stockNumber, firstRow: 0, rows),
            _effectFailures);
        _values.ReportAbandonedRows(in context, _stockEffects, _effectFailures.AsSpan(0, rows));
    }
}
