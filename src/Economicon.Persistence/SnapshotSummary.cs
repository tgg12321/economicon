// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Persistence;

/// <summary>
/// What a snapshot read back from bytes holds, for a host or an agent to look at without restoring it
/// (<see cref="SavedWorld.Summary"/>): the tick, every store by <c>pack:name</c> with its byte count and
/// hash, the ID table's sections, and the chunks the snapshot was written as.
/// </summary>
public sealed class SnapshotSummary
{
    private readonly SavedStore[] _stores;
    private readonly ulong[] _storeHashes;
    private readonly int[] _chunkByteCounts;

    internal SnapshotSummary(
        long tick,
        IdTable ids,
        SavedStore[] stores,
        ulong[] storeHashes,
        int[] chunkByteCounts,
        int uncompressedByteCount)
    {
        _stores = stores;
        _storeHashes = storeHashes;
        _chunkByteCounts = chunkByteCounts;
        Tick = tick;
        Ids = ids;
        UncompressedByteCount = uncompressedByteCount;
    }

    /// <summary>The number of the tick the saved world would have run next.</summary>
    public long Tick { get; }

    /// <summary>
    /// The snapshot's ID table: its sections and their entries, which is where the dense integers the
    /// snapshot's bytes use are read back as <c>pack:name</c>.
    /// </summary>
    public IdTable Ids { get; }

    /// <summary>How many bytes the snapshot's state came to before it was compressed.</summary>
    public int UncompressedByteCount { get; }

    /// <summary>How many stores the snapshot holds.</summary>
    public int StoreCount => _stores.Length;

    /// <summary>How many chunks the snapshot was written as, not counting its end marker.</summary>
    public int ChunkCount => _chunkByteCounts.Length;

    /// <summary>
    /// The <paramref name="index"/>th store's identity, in the saved world's own store order.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The snapshot has no such store.</exception>
    public NamespacedId StoreIdAt(int index) => _stores[StoreIndex(index)].Id;

    /// <summary>How many bytes the <paramref name="index"/>th store's byte form came to.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The snapshot has no such store.</exception>
    public int StoreByteCountAt(int index) => _stores[StoreIndex(index)].Length;

    /// <summary>
    /// The hash of the <paramref name="index"/>th store's bytes as the snapshot holds them, which is M1's
    /// state hash of exactly the bytes that store wrote: nothing compressed is hashed or compared.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The snapshot has no such store.</exception>
    public ulong StoreHashAt(int index) => _storeHashes[StoreIndex(index)];

    /// <summary>
    /// How many compressed bytes the <paramref name="chunk"/>th chunk held, in the order they were written.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The snapshot has no such chunk.</exception>
    public int ChunkByteCountAt(int chunk)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(chunk);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(chunk, _chunkByteCounts.Length);
        return _chunkByteCounts[chunk];
    }

    private int StoreIndex(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _stores.Length);
        return index;
    }
}
