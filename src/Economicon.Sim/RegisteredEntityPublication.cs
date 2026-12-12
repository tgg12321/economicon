// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A publication of the entities that have a given set of components: one row an entity, carrying its
/// <see cref="EntityId"/> and one value from each of those components, the rows of each archetype table
/// side by side in the order the world visits its tables in and in ascending entity order within each
/// (design section 4.3).
/// </summary>
/// <remarks>
/// A spawn or a removal moves every row after it, so the values of the tick before cannot keep their row:
/// this works out where each of this tick's rows was in the publication before it and hands that over with
/// the rows, which is what lets a frame blend one entity's own two places.
/// </remarks>
internal sealed class RegisteredEntityPublication : RegisteredPublication
{
    // A row whose entity was not in the publication before this one, which is an entity spawned since: it
    // blends from its own value, so a frame does not slide it in from somewhere it never was.
    private const int NotThereBefore = -1;

    // Component by component, side by side: the component to read and whether its values are counts rather
    // than Fixed64 values. Resolved at world build, so the copy asks nothing per tick.
    private readonly Component[] _components;
    private readonly bool[] _holdsCounts;

    private readonly EntityQuery _entities;

    // This tick's entities in row order and the publication before's, and the rows each archetype table had
    // in each. The two swap after every publication, so neither is ever copied twice and nothing is
    // allocated after a subscription's first copy.
    private EntityId[] _ids = [];
    private EntityId[] _idsBefore = [];
    private PublishedArchetype[] _archetypes = [];
    private PublishedArchetype[] _archetypesBefore = [];
    private int _archetypeCount;
    private int _archetypeCountBefore;
    private int _rowCount;

    // Where each of this tick's rows was in the publication before it, or NotThereBefore.
    private int[] _fromRows = [];

    internal RegisteredEntityPublication(
        NamespacedId id,
        NamespacedId module,
        Component[] components,
        bool[] holdsCounts,
        EntityQuery entities,
        IWorldStore[] reads,
        bool previousValues)
        : base(id, module, reads, previousValues)
    {
        _components = components;
        _holdsCounts = holdsCounts;
        _entities = entities;
    }

    private protected override void CopyValues(Publication subscriber)
    {
        this.RefuseMoreEntitiesThanTheReaderHolds(this.Entities(), subscriber.RowCapacity);
        if (PreviousValues)
        {
            this.MakeRoomFor(subscriber.RowCapacity);
        }

        var row = 0;
        var archetype = 0;
        var before = default(ArchetypesBefore);
        foreach (var entities in _entities)
        {
            var ids = entities.Ids;
            subscriber.CopyIds(ids);
            for (var column = 0; column < _components.Length; column++)
            {
                var values = _components[column].RowBytes(entities.Table, ids.Length);
                if (_holdsCounts[column])
                {
                    subscriber.Copy(column, MemoryMarshal.Cast<byte, long>(values));
                }
                else
                {
                    subscriber.Copy(column, MemoryMarshal.Cast<byte, Fixed64>(values));
                }
            }

            if (PreviousValues)
            {
                this.WhereEachRowWasBefore(entities.Table, ids, row, ref before);
                ids.CopyTo(_ids.AsSpan(row));
                _archetypes[archetype++] = new PublishedArchetype(entities.Table, ids.Length);
            }

            row += ids.Length;
        }

        _archetypeCount = archetype;
        _rowCount = row;
    }

    private protected override void Hand(Publication subscriber, long tick)
    {
        subscriber.Publish(tick, PreviousValues ? _fromRows.AsSpan(0, _rowCount) : []);
        if (!PreviousValues)
        {
            return;
        }

        (_ids, _idsBefore) = (_idsBefore, _ids);
        (_archetypes, _archetypesBefore) = (_archetypesBefore, _archetypes);
        _archetypeCountBefore = _archetypeCount;
    }

    // The publications this reader was handed before belong to ticks it was not subscribed on, so nothing a
    // row could blend from is left: every row of its first publication blends from its own value.
    private protected override void SubscriberChanged() => _archetypeCountBefore = 0;

    private int Entities()
    {
        var rows = 0;
        foreach (var entities in _entities)
        {
            rows += entities.Ids.Length;
        }

        return rows;
    }

    private void RefuseMoreEntitiesThanTheReaderHolds(int rows, int capacity)
    {
        if (rows <= capacity)
        {
            return;
        }

        // Refused before a row is copied, so nothing half-copied is handed over. The buffers belong to the
        // reader's side, which passes in how many rows they hold, and the sim cannot grow what it does not
        // own without allocating on its own thread (work/m4-publication/progress.md, T7).
        throw new InvalidOperationException(string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"Publication '{Id}' of module '{Module}' has {rows} entities to copy and its reader keeps room "
            + $"for {capacity} rows: the reader's side passes in how many rows its buffers hold."));
    }

    private void MakeRoomFor(int capacity)
    {
        if (_fromRows.Length == capacity)
        {
            return;
        }

        // Once a subscription, never in a tick of its own: the reader's capacity is fixed for as long as it
        // is subscribed, and a world of the same reader's capacity reuses these.
        _ids = new EntityId[capacity];
        _idsBefore = new EntityId[capacity];
        _fromRows = new int[capacity];
        _archetypes = new PublishedArchetype[_entities.TableCount];
        _archetypesBefore = new PublishedArchetype[_entities.TableCount];
    }

    // Where the rows of one archetype table were in the publication before this one. Both lists are in
    // ascending entity order, and the tables come in the one order they are visited in, so one walk over
    // each settles every row: no lookup, no allocation and no search.
    private void WhereEachRowWasBefore(
        int table, ReadOnlySpan<EntityId> ids, int row, ref ArchetypesBefore before)
    {
        while (before.At < _archetypeCountBefore && _archetypesBefore[before.At].Table < table)
        {
            before.Row += _archetypesBefore[before.At].Rows;
            before.At++;
        }

        var from = _fromRows.AsSpan(row, ids.Length);
        if (before.At >= _archetypeCountBefore || _archetypesBefore[before.At].Table != table)
        {
            // The table held no row in the publication before this one, so every entity in it is new to the
            // reader.
            from.Fill(NotThereBefore);
            return;
        }

        var wereThere = _idsBefore.AsSpan(before.Row, _archetypesBefore[before.At].Rows);
        var at = 0;
        for (var i = 0; i < ids.Length; i++)
        {
            while (at < wereThere.Length && wereThere[at] < ids[i])
            {
                at++;
            }

            from[i] = at < wereThere.Length && wereThere[at] == ids[i] ? before.Row + at : NotThereBefore;
        }
    }

    // How far the walk over the archetype tables of the publication before this one has come: which of them
    // and which of its rows.
    [StructLayout(LayoutKind.Auto)]
    private struct ArchetypesBefore
    {
        internal int At;
        internal int Row;
    }
}
