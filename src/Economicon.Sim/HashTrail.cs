// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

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
    private ulong? _restoredHash;

    // Where the hashes of a tick the trail is not recording are gathered to be combined. Taken once with
    // the ring, so a host that asks for the world's hash at such a tick allocates nothing for it either.
    private readonly ulong[] _now;

    internal HashTrail(WorldStores stores, int tickCapacity)
    {
        _stores = stores;
        TickCapacity = tickCapacity;
        _ticks = new long[tickCapacity];
        _hashes = new ulong[tickCapacity * stores.All.Length];
        _now = new ulong[stores.All.Length];
    }

    /// <summary>How many of the latest hash ticks the trail keeps.</summary>
    public int TickCapacity { get; }

    /// <summary>
    /// How many stores each hash tick has an entry for: the world's stores, so the last this many entries are
    /// the latest hash tick's.
    /// </summary>
    public int StoreCount => _stores.All.Length;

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
    /// The latest hash tick's store hashes as one number: xxHash3 over them in the trail's order, each as its
    /// eight little-endian bytes, so any xxHash3 tool reaches the same number from the entries the trail
    /// gives (work/m1-table-stores-hashing/progress.md, T8).
    /// </summary>
    /// <exception cref="InvalidOperationException">The trail holds no hash tick and no state has been restored.</exception>
    internal ulong HashOfTheLatestTick()
    {
        if (_ticksHeld == 0)
        {
            if (_restoredHash is { } restored)
            {
                return restored;
            }

            throw new InvalidOperationException(
                "The world has closed no hash tick yet, so it has no state hash: advance it first.");
        }

        // A hash tick's hashes are one run of the ring, so they are hashed where they lie. As they are in
        // memory is little-endian wherever a world exists: none is built on any other machine.
        var newest = (_nextTick == 0 ? TickCapacity : _nextTick) - 1;
        return StateHash.Of(MemoryMarshal.AsBytes(_hashes.AsSpan(newest * StoreCount, StoreCount)));
    }

    /// <summary>
    /// The hash of the bytes the store at <paramref name="order"/> was restored from, kept for
    /// <see cref="ResetToWhatWasRestored"/> to combine. Taken from the bytes the store read rather than from
    /// the store itself, so a store the saved world had written since its own last hash keeps that mark.
    /// </summary>
    internal void RestoredFrom(int order, ReadOnlySpan<byte> bytes) => _now[order] = StateHash.Of(bytes);

    /// <summary>
    /// Clears every recorded tick, as for a fresh world restored from the same state: saved states carry no
    /// hash history. Keeps what <see cref="RestoredFrom"/> recorded, combined, as the restored state's hash
    /// until a checkpoint closes.
    /// </summary>
    internal void ResetToWhatWasRestored()
    {
        _restoredHash = StateHash.Of(MemoryMarshal.AsBytes(_now.AsSpan()));
        _nextTick = 0;
        _ticksHeld = 0;
    }

    /// <summary>
    /// Every store's hash as it stands right now, combined as <see cref="HashOfTheLatestTick"/> combines a
    /// recorded tick's: the same number that tick would give had the trail recorded it. Nothing is written
    /// to the trail, so what it holds is untouched (see <see cref="World.StateHashNow"/>).
    /// </summary>
    internal ulong HashOfTheStoresNow()
    {
        var stores = _stores.All;
        for (var store = 0; store < stores.Length; store++)
        {
            _now[store] = stores[store].Hash();
        }

        return StateHash.Of(MemoryMarshal.AsBytes(_now.AsSpan()));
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
