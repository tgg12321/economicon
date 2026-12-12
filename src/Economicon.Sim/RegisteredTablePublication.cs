// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A publication of the columns of a world's table stores: one span of values a column, copied as the rows
/// the store itself has, so a row means the same thing from one tick to the next and the values of the tick
/// before keep their place.
/// </summary>
internal sealed class RegisteredTablePublication : RegisteredPublication
{
    // Column by column, side by side: the store to read, which of its columns, and whether that column
    // holds counts rather than Fixed64 values. Resolved at world build so the copy asks nothing per tick.
    private readonly TableStore[] _stores;
    private readonly int[] _columns;
    private readonly bool[] _holdsCounts;

    internal RegisteredTablePublication(
        NamespacedId id,
        NamespacedId module,
        TableStore[] stores,
        int[] columns,
        bool[] holdsCounts,
        IWorldStore[] reads,
        bool previousValues)
        : base(id, module, reads, previousValues)
    {
        _stores = stores;
        _columns = columns;
        _holdsCounts = holdsCounts;
    }

    private protected override void CopyValues(Publication subscriber)
    {
        for (var column = 0; column < _stores.Length; column++)
        {
            if (_holdsCounts[column])
            {
                subscriber.Copy(column, _stores[column].Read<long>(_columns[column]));
            }
            else
            {
                subscriber.Copy(column, _stores[column].Read<Fixed64>(_columns[column]));
            }
        }
    }

    private protected override void Hand(Publication subscriber, long tick) => subscriber.Publish(tick);
}
