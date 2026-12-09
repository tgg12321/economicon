// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// The hash of every store of one world at each of its latest hash ticks (design section 6): what two runs
/// compare to see whether they hold the same world and, when they do not, the tick and the store they first
/// differ in. A ring: once it holds <see cref="TickCapacity"/> hash ticks, each new one drops the oldest.
/// </summary>
public sealed class HashTrail
{
    private readonly WorldStores _stores;

    // Tick-major, as the world's ring of system times is: a hash tick fills one run of the hashes in store
    // order, and its number is kept once, not once per store. Taken once, so a tick never allocates
    // (work/m1-table-stores-hashing/progress.md, T7).
    private readonly long[] _ticks;
    private readonly ulong[] _hashes;
    private int _nextTick;
    private int _ticksHeld;

    internal HashTrail(WorldStores stores, int tickCapacity)
    {
        _stores = stores;
        TickCapacity = tickCapacity;
        _ticks = new long[tickCapacity];
        _hashes = new ulong[tickCapacity * stores.All.Length];
    }

    /// <summary>How many of the latest hash ticks the trail keeps.</summary>
    public int TickCapacity { get; }

    /// <summary>How many entries the trail holds right now: one per store for every hash tick it keeps.</summary>
    public int Count => _ticksHeld * _stores.All.Length;

    /// <summary>
    /// The entry at <paramref name="index"/> in the trail's one order: the oldest hash tick held first, and
    /// within a tick the stores in ordinal ID order, whatever order their modules registered them in.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is negative or is not under <see cref="Count"/>.
    /// </exception>
    public HashTrailEntry this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);

            var stores = _stores.All;
            var oldest = _ticksHeld < TickCapacity ? 0 : _nextTick;
            var slot = (oldest + (index / stores.Length)) % TickCapacity;
            var store = index % stores.Length;
            return new HashTrailEntry(_ticks[slot], stores[store].Id, _hashes[(slot * stores.Length) + store]);
        }
    }

    /// <summary>
    /// Records every store's hash as it stands when <paramref name="tick"/> closes. A store nothing wrote
    /// since its last hash answers with the hash it has, so recording it costs no hashing.
    /// </summary>
    internal void Record(long tick)
    {
        var stores = _stores.All;
        var slot = _nextTick * stores.Length;
        _ticks[_nextTick] = tick;
        for (var store = 0; store < stores.Length; store++)
        {
            _hashes[slot + store] = stores[store].Hash();
        }

        _nextTick = _nextTick + 1 == TickCapacity ? 0 : _nextTick + 1;
        if (_ticksHeld < TickCapacity)
        {
            _ticksHeld++;
        }
    }
}
