// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

public sealed partial class World
{
    // Nothing until a watch is set, which only a world that checks store access allows: a world without one
    // costs the tick a test of this field per system and nothing else.
    private Watches? _watches;

    /// <summary>
    /// How many of the latest changes the world's watches keep
    /// (<see cref="WorldBuilder.WatchedChangeCapacity"/>), after which each change overwrites the oldest one
    /// held. <see cref="WatchedChangesLogged"/> counts them all, the dropped ones among them.
    /// </summary>
    public int WatchedChangeCapacity { get; private set; }

    /// <summary>How many of the latest changes the world's watches still hold.</summary>
    public int WatchedChangeCount => _watches?.Count ?? 0;

    /// <summary>How many changes the world's watches saw in all, however many of them it still holds.</summary>
    public long WatchedChangesLogged => _watches?.Logged ?? 0;

    /// <summary>
    /// Watches what <paramref name="query"/> names, from the values it holds now: an entity, a field of one,
    /// a row of a table store or a field of one. Each change is logged as a <see cref="WatchedChange"/> with
    /// the tick, the system that made it and what the value was and is.
    ///
    /// <para>
    /// A watch compares its values after every system that declared one of their stores to write, so it
    /// belongs to a development run and not to a run a budget is measured on, and a world built without the
    /// store-access checks refuses one.
    /// </para>
    /// </summary>
    /// <param name="query">What to watch, in the form <see cref="StateQuery.Form"/>.</param>
    /// <exception cref="InvalidOperationException">This world does not check store access.</exception>
    /// <exception cref="ArgumentException">
    /// The query names a whole store or a metric series, neither of which is a value to compare, or state
    /// this world does not hold.
    /// </exception>
    public void Watch(StateQuery query)
    {
        if (!ChecksStoreAccess)
        {
            throw new InvalidOperationException(
                "This world does not check store access, so it cannot watch its state: a watch compares the "
                + "values it names after each system that writes them, which a run measured for speed does "
                + "not pay for. Build the world with ChecksStoreAccess on to watch it.");
        }

        var watches = _watches ??= new Watches(this, WatchedChangeCapacity);
        watches.Set(query);
    }

    /// <summary>
    /// The change <paramref name="index"/> places after the oldest one the world still holds, so index 0 is
    /// the oldest held and <see cref="WatchedChangeCount"/> - 1 the latest.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is negative or is not under <see cref="WatchedChangeCount"/>.
    /// </exception>
    public WatchedChange GetWatchedChange(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, WatchedChangeCount);

        return _watches!.At(index);
    }

    /// <summary>Whether any watch is set, which is what the tick tests once per system.</summary>
    internal bool Watching => _watches is not null;

    internal bool SystemWrites(int order, IWorldStore store) => _access.Writes(InRunOrder(order), store);
}
