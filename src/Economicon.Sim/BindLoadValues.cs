// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// The entity side of the <c>bind-load</c> scenario: the seven whole numbers every entity carries, the tick
/// that spawns them all, and the tick that changes every n-th row's first value. It reaches the entities
/// only through the public API, as a mod does; <see cref="BindLoadModule"/> is what a host registers.
/// </summary>
internal sealed class BindLoadValues
{
    // How far the rows a tick changes lie from the rows the tick before it changed: a prime, so the changes
    // walk over the rows instead of landing on the ones the tick before them changed (CoreLoad's own stride).
    private const long ChangeStride = 7_919;

    private readonly Component<long>[] _values;

    // One archetype, so every entity of the world carries every value the publication copies and the rows
    // never move: a bound table's row stays the row of the same entity for the whole run.
    private readonly Archetype _valued;

    private readonly EntityQuery _every;

    private readonly int _rows;
    private readonly int _changedRowStride;

    /// <summary>
    /// Registers the load's components, archetype and query with the world being built, and keeps what it is
    /// handed for that world: a module registers one load per world it is built into.
    /// </summary>
    internal BindLoadValues(ModuleBuilder builder, int rows, int changedRowStride)
    {
        _values = new Component<long>[BindLoadModule.ValuesPerEntity];
        for (var value = 0; value < _values.Length; value++)
        {
            _values[value] = builder.AddComponent<long>(BindLoadModule.ValueId(value));
        }

        _valued = builder.AddArchetype(_values);
        _every = builder.AddQuery(_values[0]);
        _rows = rows;
        _changedRowStride = changedRowStride;
    }

    /// <summary>
    /// Spawns every row on the world's first tick, and on every tick after it changes one value of every
    /// n-th row, from a place that walks on each tick.
    /// </summary>
    internal void Change(in SystemContext context)
    {
        if (context.Tick == 0)
        {
            this.Fill(in context);
            return;
        }

        // Where the tick's changes start, within the stride between one changed row and the next.
        var at = (int)(context.Tick * ChangeStride % _changedRowStride);
        var rowsBefore = 0;
        foreach (var table in _every)
        {
            var values = _values[0].Write(table);

            // The table's rows are a slice of the load's, so the first of its rows to change is the first
            // whose place among them all is a whole number of strides past the tick's start.
            var first = ((at - (rowsBefore % _changedRowStride)) + _changedRowStride) % _changedRowStride;
            for (var row = first; row < values.Length; row += _changedRowStride)
            {
                // The tick is in the value, so a changed row never holds the value it held before and a tick
                // that was skipped or run twice shows in the world's hash.
                values[row] = context.Tick + rowsBefore + row;
            }

            rowsBefore += values.Length;
        }
    }

    // Every row at once on the world's first tick: the load has no churn, so this is the only tick that
    // spawns and the world holds the size it was built for from the tick after it.
    private void Fill(in SystemContext context)
    {
        for (var row = 0; row < _rows; row++)
        {
            var spawned = context.Spawn(_valued);
            for (var value = 0; value < _values.Length; value++)
            {
                // A number no other row and no other column of the first publication holds, so a table over
                // it shows a different number in every cell.
                spawned.Set(_values[value], row + (value * (long)_rows));
            }
        }
    }
}
