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

        if (first.GetStore(id) is TableStore table && second.GetStore(id) is TableStore other)
        {
            BetweenTables(table, other, id, into);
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
}
