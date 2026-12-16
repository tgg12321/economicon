// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// Two worlds' stores of the same ID compared field by field: what a caller holding two states restored into
/// two worlds reads out of them to say where they parted.
/// </summary>
/// <remarks>
/// A store's values are named off the world and not off its bytes because the types of a table store's
/// columns and of a component's fields are registration data, in no byte of the store itself
/// (<see cref="StoredFields"/>).
/// </remarks>
public static class WorldStateDiff
{
    /// <summary>
    /// Lists how the store <paramref name="id"/> in <paramref name="first"/> differs from the store of that
    /// ID in <paramref name="second"/>, adding each difference to <paramref name="into"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">A world or the listing is null.</exception>
    /// <exception cref="KeyNotFoundException">Either world has no store of that ID.</exception>
    public static void Between(World first, World second, NamespacedId id, StateDifferences into)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(into);

        var held = first.GetStore(id);
        var there = second.GetStore(id);
        if (held is TableStore table && there is TableStore otherTable)
        {
            BetweenTables(table, otherTable, id, into);
        }
        else if (held is Component component && there is Component otherComponent)
        {
            BetweenComponents(first, second, component, otherComponent, id, into);
        }
        else if (held is EntityIdStore && there is EntityIdStore)
        {
            BetweenTheEntitiesOf(first, second, id, into);
        }
    }

    private static void BetweenTables(TableStore first, TableStore second, NamespacedId id, StateDifferences into)
    {
        if (!TheSameForm(first, second))
        {
            into.Add(StateDifference.OfAStoreWhoseFormDiffers(id));
            return;
        }

        var kinds = StoredFields.TheKindsIn(first);
        for (var row = 0; row < first.RowCount; row++)
        {
            for (var column = 0; column < kinds.Length; column++)
            {
                var held = StoredFields.ValueAt(first, kinds, column, row);
                var there = StoredFields.ValueAt(second, kinds, column, row);
                if (held != there)
                {
                    into.Add(StateDifference.OfARow(id, row, column, held, there));
                }
            }
        }
    }

    // Values can only be read field by field where both tables hold the same fields: a world matches the
    // snapshot restored into it, so two worlds of different modules can still hold a store of one ID in two
    // forms, and that difference is the store's, not any row's.
    private static bool TheSameForm(TableStore first, TableStore second)
    {
        if (first.RowCount != second.RowCount || first.ColumnCount != second.ColumnCount)
        {
            return false;
        }

        for (var column = 0; column < first.ColumnCount; column++)
        {
            if (first.ColumnTypeAt(column) != second.ColumnTypeAt(column))
            {
                return false;
            }
        }

        return true;
    }

    // An entity exists where its slot's reuse counter says it does, so the two allocators' counters name
    // every entity only one of the worlds holds, whatever components it is made of and whether it has any.
    private static void BetweenTheEntitiesOf(World first, World second, NamespacedId id, StateDifferences into)
    {
        var counters = first.Entities.ReuseCounters;
        var others = second.Entities.ReuseCounters;
        for (var slot = 0; slot < int.Max(counters.Length, others.Length); slot++)
        {
            var held = TheLiveEntityAt(counters, slot);
            var there = TheLiveEntityAt(others, slot);
            if (held == there)
            {
                continue;
            }

            if (held is { } only)
            {
                into.Add(StateDifference.OfAnEntityOnlyIn(id, only, StateDifferenceSide.TheFirst));
            }

            if (there is { } another)
            {
                into.Add(StateDifference.OfAnEntityOnlyIn(id, another, StateDifferenceSide.TheSecond));
            }
        }
    }

    // Entities are walked by slot and not by the row they sit in, because two worlds that parted put the
    // same entity in different rows of their tables, while a slot and its reuse counter name the same entity
    // in both.
    private static void BetweenComponents(
        World first, World second, Component held, Component there, NamespacedId id, StateDifferences into)
    {
        if (!TheSameForm(held, there))
        {
            into.Add(StateDifference.OfAStoreWhoseFormDiffers(id));
            return;
        }

        var kinds = StoredFields.TheKindsIn(held);
        var counters = first.Entities.ReuseCounters;
        var others = second.Entities.ReuseCounters;
        for (var slot = 0; slot < int.Max(counters.Length, others.Length); slot++)
        {
            BetweenTheEntitiesAt(
                held, there, kinds, TheLiveEntityAt(counters, slot), TheLiveEntityAt(others, slot), id, into);
        }
    }

    // The entity a slot holds, or none where the slot is past what the world ever handed out or holds an
    // entity that has been removed (an even reuse counter).
    private static EntityId? TheLiveEntityAt(ReadOnlySpan<uint> counters, int slot)
    {
        if (slot >= counters.Length)
        {
            return null;
        }

        var reuse = counters[slot];
        return (reuse & 1) == 1 ? new EntityId(slot, reuse) : null;
    }

    private static void BetweenTheEntitiesAt(
        Component held,
        Component there,
        StoredValueKind[] kinds,
        EntityId? first,
        EntityId? second,
        NamespacedId id,
        StateDifferences into)
    {
        if (first == second && first is { } shared && held.Holds(shared) && there.Holds(shared))
        {
            BetweenTheFieldsOf(held, there, kinds, shared, id, into);
            return;
        }

        OnlyIn(held, first, StateDifferenceSide.TheFirst, id, into);
        OnlyIn(there, second, StateDifferenceSide.TheSecond, id, into);
    }

    private static void OnlyIn(
        Component component, EntityId? entity, StateDifferenceSide side, NamespacedId id, StateDifferences into)
    {
        if (entity is { } only && component.Holds(only))
        {
            into.Add(StateDifference.OfAnEntityOnlyIn(id, only, side));
        }
    }

    private static void BetweenTheFieldsOf(
        Component held,
        Component there,
        StoredValueKind[] kinds,
        EntityId entity,
        NamespacedId id,
        StateDifferences into)
    {
        for (var field = 0; field < kinds.Length; field++)
        {
            var value = StoredFields.ValueOf(held, kinds, field, entity);
            var another = StoredFields.ValueOf(there, kinds, field, entity);
            if (value != another)
            {
                into.Add(StateDifference.OfAField(id, entity, field, value, another));
            }
        }
    }

    private static bool TheSameForm(Component first, Component second)
    {
        if (first.FieldCount != second.FieldCount)
        {
            return false;
        }

        for (var field = 0; field < first.FieldCount; field++)
        {
            if (first.FieldTypeAt(field) != second.FieldTypeAt(field))
            {
                return false;
            }
        }

        return true;
    }
}
