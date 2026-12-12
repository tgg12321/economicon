// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The entities of one archetype: their IDs in ascending order and, in the same row order, one dense column
/// per component, which the components themselves hold (design section 4.3). Spawns and removals reach it a
/// batch at a time and are merged in at once, so the rows are in ID order whenever a system runs
/// (work/m1-entities/progress.md, T1, layout A).
/// </summary>
internal sealed class ArchetypeTable
{
    // What a list that started empty grows to first.
    private const int FirstRows = 16;

    private readonly Component[] _components;
    private readonly int _maximumRows;

    private EntityId[] _ids;
    private int _count;

    private int _stagedCapacity;
    private int _stagedCount;

    // The batch being gathered: the rows to remove, and the spawns with, beside each, the slot of its ID,
    // which is what the spawns are sorted by.
    private int[] _removedRows = [];
    private int _removedCount;
    private SpawnedRow[] _spawns = [];
    private int[] _spawnSlots = [];
    private int _spawnCount;

    /// <summary>The table numbered <paramref name="number"/>, with a column in each of its components.</summary>
    internal ArchetypeTable(int number, Component[] components, int startingRows, int maximumRows)
    {
        Number = number;
        _components = components;
        _maximumRows = maximumRows;
        _ids = new EntityId[startingRows];
        _stagedCapacity = startingRows;
        foreach (var component in components)
        {
            component.AddTable(this, startingRows);
        }
    }

    /// <summary>The table's number among the world's tables, which are numbered in the order they are visited in.</summary>
    internal int Number { get; }

    /// <summary>The components of the table's archetype: what each of its entities has.</summary>
    internal ReadOnlySpan<Component> Components => _components;

    /// <summary>The IDs of the table's entities in row order, which is ascending ID order.</summary>
    internal ReadOnlySpan<EntityId> Ids => _ids.AsSpan(0, _count);

    /// <summary>Whether <paramref name="row"/> is a row of the table and <paramref name="entity"/>'s.</summary>
    internal bool Holds(int row, EntityId entity) => (uint)row < (uint)_count && _ids[row] == entity;

    /// <summary>Whether the table's archetype has every one of <paramref name="components"/>.</summary>
    internal bool HasEvery(ReadOnlySpan<Component> components)
    {
        foreach (var component in components)
        {
            if (Array.IndexOf(_components, component) < 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>A staging row of zeros for an entity to be spawned here.</summary>
    internal StagedSpawn Stage()
    {
        if (_stagedCount == _stagedCapacity)
        {
            _stagedCapacity = Doubled(_stagedCapacity);
            foreach (var component in _components)
            {
                component.GrowStaged(Number, _stagedCapacity);
            }
        }

        return new StagedSpawn(Number, _stagedCount++);
    }

    /// <summary>
    /// Drops every row staged and not yet merged, which a tick that threw before its batch leaves: the
    /// values stay in the staging rows and the next tick stages over them.
    /// </summary>
    internal void DropStaged() => _stagedCount = 0;

    /// <summary>Adds the removal of <paramref name="row"/> to the batch.</summary>
    internal void Remove(int row)
    {
        if (_removedCount == _removedRows.Length)
        {
            Array.Resize(ref _removedRows, Doubled(_removedRows.Length));
        }

        _removedRows[_removedCount++] = row;
    }

    /// <summary>Adds the spawn of <paramref name="id"/>, with the values staged in <paramref name="stagedRow"/>, to the batch.</summary>
    internal void Spawn(EntityId id, int stagedRow)
    {
        if (_spawnCount == _spawns.Length)
        {
            var grown = Doubled(_spawns.Length);
            Array.Resize(ref _spawns, grown);
            Array.Resize(ref _spawnSlots, grown);
        }

        _spawns[_spawnCount] = new SpawnedRow(id, stagedRow);
        _spawnSlots[_spawnCount++] = id.Slot;
    }

    /// <summary>
    /// Applies the batch: the removed rows go, the spawned rows come in where their IDs belong, and
    /// <paramref name="locations"/>, by slot, is told of every row that came or moved.
    /// </summary>
    internal void Merge(RowMerge merge, Span<EntityLocation> locations)
    {
        if (_removedCount == 0 && _spawnCount == 0)
        {
            return;
        }

        var removed = _removedRows.AsSpan(0, _removedCount);
        var spawns = _spawns.AsSpan(0, _spawnCount);
        var rows = _spawnSlots.AsSpan(0, _spawnCount);

        // Rows are in ID order, so sorted rows are sorted IDs. Live IDs differ in their slots, so the slot
        // alone orders the spawns.
        removed.Sort();
        rows.Sort(spawns);
        TurnSlotsIntoTheRowsTheyGoBefore(rows);

        HoldRows(_count + spawns.Length - removed.Length);
        merge.Plan(_count, removed, rows);
        merge.Move(_ids);
        foreach (var component in _components)
        {
            component.Move(Number, merge);
        }

        Relocate(merge.Runs, locations);
        for (var i = 0; i < spawns.Length; i++)
        {
            _ids[rows[i]] = spawns[i].Id;
            locations[spawns[i].Id.Slot] = new EntityLocation(Number, rows[i]);
        }

        foreach (var component in _components)
        {
            component.Place(Number, spawns, rows, _stagedCount);

            // The entity IDs are in a component's bytes, so rows that came or went wrote every one of them.
            component.MarkWritten();
        }

        _count += spawns.Length - removed.Length;
        _removedCount = 0;
        _spawnCount = 0;
        _stagedCount = 0;
    }

    /// <summary>
    /// Replaces the table's rows with <paramref name="ids"/>, in ascending ID order as a table's rows are,
    /// and tells <paramref name="locations"/> where each of them is: what a world loaded from a snapshot
    /// does to every table, from the entity IDs a component's byte form holds. The values of each column
    /// are its own component's to read back; a batch gathered and not yet merged is dropped, as the rows it
    /// was gathered against are gone.
    /// </summary>
    internal void Restore(ReadOnlySpan<EntityId> ids, Span<EntityLocation> locations)
    {
        HoldRows(ids.Length);
        ids.CopyTo(_ids);
        _count = ids.Length;
        _removedCount = 0;
        _spawnCount = 0;
        _stagedCount = 0;
        for (var row = 0; row < ids.Length; row++)
        {
            locations[ids[row].Slot] = new EntityLocation(Number, row);
        }
    }

    private static int Doubled(int capacity) => int.Max(FirstRows, checked(capacity * 2));

    // The slots come in ascending order, so each search starts where the last one ended.
    private void TurnSlotsIntoTheRowsTheyGoBefore(Span<int> slots)
    {
        var from = 0;
        for (var i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            var until = _count;
            while (from < until)
            {
                var middle = from + ((until - from) / 2);
                if (_ids[middle].Slot < slot)
                {
                    from = middle + 1;
                }
                else
                {
                    until = middle;
                }
            }

            slots[i] = from;
        }
    }

    private void HoldRows(int rows)
    {
        if (rows <= _ids.Length)
        {
            return;
        }

        // Doubling, up to what the world may hold at once: the bound its host built it with.
        var doubled = long.Min((long)_ids.Length * 2, _maximumRows);
        var grown = (int)long.Max(rows, doubled);
        Array.Resize(ref _ids, grown);
        foreach (var component in _components)
        {
            component.Grow(Number, grown);
        }
    }

    private void Relocate(ReadOnlySpan<RowRun> moved, Span<EntityLocation> locations)
    {
        foreach (var run in moved)
        {
            var from = run.From + run.Shift;
            for (var row = from; row < from + run.Length; row++)
            {
                locations[_ids[row].Slot] = new EntityLocation(Number, row);
            }
        }
    }
}
