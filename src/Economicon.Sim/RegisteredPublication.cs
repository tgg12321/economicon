// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One publication of a built world: what it copies, resolved to the world's own stores, the view
/// subscribed to it, and how many times the world has copied it. The copy runs in
/// <see cref="SystemPhase.Publish"/> on the sim thread; a subscription is asked for from the reader's
/// thread and taken up at the next copy.
/// </summary>
internal sealed class RegisteredPublication
{
    // Column by column, side by side: the store to read, which of its columns, and whether that column
    // holds counts rather than Fixed64 values. Resolved at world build so the copy asks nothing per tick.
    private readonly TableStore[] _stores;
    private readonly int[] _columns;
    private readonly bool[] _holdsCounts;

    // What a reader asked for and the sim has not taken up yet. The reader writes it and the sim takes it,
    // both without waiting, so a view subscribes while the world advances.
    private Publication? _requested;

    private Publication? _subscriber;

    // The check of the world that owns the publication, when that world checks store access.
    private SystemStoreAccess? _check;

    internal RegisteredPublication(
        NamespacedId id,
        NamespacedId module,
        TableStore[] stores,
        int[] columns,
        bool[] holdsCounts,
        IWorldStore[] reads)
    {
        Id = id;
        Module = module;
        _stores = stores;
        _columns = columns;
        _holdsCounts = holdsCounts;
        Reads = reads;
    }

    /// <summary>The publication's stable identity, <c>pack:name</c>.</summary>
    internal NamespacedId Id { get; }

    /// <summary>The module that declared it, which a refusal about its reads names.</summary>
    internal NamespacedId Module { get; }

    /// <summary>The stores it declared to read, resolved to the world's own.</summary>
    internal IWorldStore[] Reads { get; }

    /// <summary>How many times the world has copied it, which is 0 for one nobody subscribed to.</summary>
    internal long CopyCount { get; private set; }

    /// <summary>From here on, a read of a store this publication did not declare is refused.</summary>
    internal void CheckedBy(SystemStoreAccess check) => _check = check;

    /// <summary>
    /// Asks for <paramref name="reader"/> to be the view this publication is copied into, from the reader's
    /// own thread: the next copy takes it up. One view at a time, so a second ask replaces the first.
    /// </summary>
    internal void Requested(Publication reader) => Volatile.Write(ref _requested, reader);

    /// <summary>
    /// Copies the tick's values into the subscriber's rows and hands them over. A publication nobody
    /// subscribed to costs the comparison below and nothing else.
    /// </summary>
    internal void Copy(long tick)
    {
        if (Volatile.Read(ref _requested) is not null)
        {
            _subscriber = Interlocked.Exchange(ref _requested, null);
        }

        if (_subscriber is null)
        {
            return;
        }

        _check?.EnterPublication(this);
        try
        {
            for (var column = 0; column < _stores.Length; column++)
            {
                if (_holdsCounts[column])
                {
                    _subscriber.Copy(column, _stores[column].Read<long>(_columns[column]));
                }
                else
                {
                    _subscriber.Copy(column, _stores[column].Read<Fixed64>(_columns[column]));
                }
            }
        }
        finally
        {
            // Also when a read was refused: the stores the publication declared are nobody's between two
            // copies, and the tick fails with the refusal.
            _check?.LeavePublication(this);
        }

        _subscriber.Publish(tick);
        CopyCount++;
    }
}
