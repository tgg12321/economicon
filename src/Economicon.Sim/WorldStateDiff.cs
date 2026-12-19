// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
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
    public static void Between(World first, World second, NamespacedId id, StateDifferences into) =>
        Walk(first, second, id, into, naming: null);

    /// <summary>
    /// The same, for two worlds each restored from a state of its own: a content reference stands for the
    /// <c>pack:name</c> its own state named the number by (<paramref name="firstNames"/> and
    /// <paramref name="secondNames"/>), so the same content numbered differently in the two worlds is no
    /// difference, and a difference reports both sides by name. Returns whether a content reference held one
    /// name under two numbers, which is what makes the two states' bytes differ where their state does not.
    /// </summary>
    /// <exception cref="ArgumentNullException">A world, the listing or either state's names is null.</exception>
    /// <exception cref="KeyNotFoundException">Either world has no store of that ID.</exception>
    public static bool Between(
        World first,
        World second,
        NamespacedId id,
        StateDifferences into,
        RestoredContentNames firstNames,
        RestoredContentNames secondNames)
    {
        ArgumentNullException.ThrowIfNull(firstNames);
        ArgumentNullException.ThrowIfNull(secondNames);

        var naming = new Naming(firstNames, secondNames);
        Walk(first, second, id, into, naming);

        return naming.Renumbered;
    }

    private static void Walk(World first, World second, NamespacedId id, StateDifferences into, Naming? naming)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(into);

        var held = first.GetStore(id);
        var there = second.GetStore(id);
        if (held is TableStore table && there is TableStore otherTable)
        {
            BetweenTables(table, otherTable, id, into, naming);
        }
        else if (held is Component component && there is Component otherComponent)
        {
            BetweenComponents(first, second, component, otherComponent, id, into, naming);
        }
        else if (held is EntityIdStore && there is EntityIdStore)
        {
            BetweenTheEntitiesOf(first, second, id, into);
        }
    }

    private static void BetweenTables(
        TableStore first, TableStore second, NamespacedId id, StateDifferences into, Naming? naming)
    {
        if (!TheSameForm(first, second))
        {
            into.Add(StateDifference.OfAStoreWhoseFormDiffers(id));
            return;
        }

        var kinds = StoredFields.TheKindsIn(first);
        for (var row = 0; row < first.RowCount; row++)
        {
            BetweenTheColumnsOf(first, second, kinds, row, id, into, naming);
        }
    }

    private static void BetweenTheColumnsOf(
        TableStore first,
        TableStore second,
        StoredValueKind[] kinds,
        int row,
        NamespacedId id,
        StateDifferences into,
        Naming? naming)
    {
        for (var column = 0; column < kinds.Length; column++)
        {
            if (kinds[column] == StoredValueKind.ContentReference && naming is not null)
            {
                if (naming.Parted(
                    StoredFields.ContentAt(first, column, row),
                    StoredFields.ContentAt(second, column, row),
                    out var named,
                    out var namedThere))
                {
                    into.Add(StateDifference.OfARow(id, row, column, named, namedThere));
                }

                continue;
            }

            var held = StoredFields.ValueAt(first, kinds, column, row);
            var there = StoredFields.ValueAt(second, kinds, column, row);
            if (held != there)
            {
                into.Add(StateDifference.OfARow(id, row, column, held, there));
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
        World first,
        World second,
        Component held,
        Component there,
        NamespacedId id,
        StateDifferences into,
        Naming? naming)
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
                held,
                there,
                kinds,
                TheLiveEntityAt(counters, slot),
                TheLiveEntityAt(others, slot),
                id,
                into,
                naming);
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
        StateDifferences into,
        Naming? naming)
    {
        if (first == second && first is { } shared && held.Holds(shared) && there.Holds(shared))
        {
            BetweenTheFieldsOf(held, there, kinds, shared, id, into, naming);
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
        StateDifferences into,
        Naming? naming)
    {
        for (var field = 0; field < kinds.Length; field++)
        {
            if (kinds[field] == StoredValueKind.ContentReference && naming is not null)
            {
                if (naming.Parted(
                    StoredFields.ContentOf(held, field, entity),
                    StoredFields.ContentOf(there, field, entity),
                    out var named,
                    out var namedThere))
                {
                    into.Add(StateDifference.OfAField(id, entity, field, named, namedThere));
                }

                continue;
            }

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

    // What the two states named their content, and whether the walk came across a reference the two worlds
    // number differently and both states name the same. That is the one way two states whose stores hold the
    // same thing have bytes that differ, so the caller reading the bytes needs to be told of it.
    private sealed class Naming(RestoredContentNames first, RestoredContentNames second)
    {
        internal bool Renumbered { get; private set; }

        // Whether two references stand for different content, and what each side holds: the pack:name its own
        // state named the number by, or the number itself where the state named no content of it.
        internal bool Parted(int held, int there, out StoredValue named, out StoredValue namedThere)
        {
            var isNamed = first.TryGetName(held, out var name);
            var isNamedThere = second.TryGetName(there, out var another);
            named = isNamed ? StoredValue.OfTheContentNamed(name) : StoredValue.OfAContentReference(held);
            namedThere = isNamedThere
                ? StoredValue.OfTheContentNamed(another)
                : StoredValue.OfAContentReference(there);
            // The bytes a reference sits in can differ where the content it names does not: a restore puts a
            // number of this run's in the saved one's place, and two states that both number their content
            // for themselves need not agree on which number a name gets. Either way the caller that compared
            // the bytes is told, so it does not call the store's form different over the numbering alone.
            Renumbered |= held != ContentRef.NoContent
                && (first.Renumbered || second.Renumbered || held != there);

            if (isNamed && isNamedThere)
            {
                return name != another;
            }

            // A reference to no content is a reference to no content on both sides, whatever either state
            // named. Past that, a number neither state names stands for content nothing can match, so holding
            // the same number is not holding the same content: states that name no content at all are the
            // exception, because then their numbers are all a reader has to go by.
            return held != there
                || (held != ContentRef.NoContent && !first.NamesNothing && !second.NamesNothing);
        }
    }
}
