// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// A save read back from its bytes (<see cref="SaveFormat"/>): what the save says about itself, the world
/// itself, and the state of the session that was playing it.
/// </summary>
internal sealed class Save
{
    private Save(SaveMetadata metadata, SavedWorld world, SaveSession? session)
    {
        Metadata = metadata;
        World = world;
        Session = session;
    }

    /// <summary>What the save says about itself, read from its head.</summary>
    internal SaveMetadata Metadata { get; }

    /// <summary>The world the save holds, read from the snapshot bytes the save carries.</summary>
    internal SavedWorld World { get; }

    /// <summary>The session that was playing the world, where the save holds one.</summary>
    internal SaveSession? Session { get; }

    /// <summary>
    /// The version each store of <see cref="World"/> was saved at, in the saved world's own store order,
    /// the one the snapshot numbers its stores in: the head carries the versions and the snapshot does not,
    /// so they are read out of the head once the two are known to name the same stores in the same order.
    /// </summary>
    internal int[] StoreVersions
    {
        get
        {
            var versions = new int[Metadata.Stores.Count];
            for (var at = 0; at < versions.Length; at++)
            {
                versions[at] = Metadata.Stores[at].Version;
            }

            return versions;
        }
    }

    /// <summary>
    /// Reads a save from <paramref name="bytes"/>. Every number is bounds-checked, so bytes that are not a
    /// save of this version are refused rather than read as one.
    /// </summary>
    /// <exception cref="ByteFormatException">The bytes are not a save this build reads.</exception>
    internal static Save Read(ReadOnlySpan<byte> bytes, SaveReadLimits limits)
    {
        var reader = new ByteReader(bytes);
        var metadata = SaveMetadata.ReadFrom(ref reader, limits);
        var chunks = ChunksIn(ref reader, limits.MaxChunkBytes);
        var world = SavedWorld.ReadFrom(
            new MemoryStream(chunks.Snapshot, writable: false),
            limits.MaxChunkBytes,
            limits.MaxSnapshotBytes);
        RefuseAHeadTheWorldDisagreesWith(metadata, world);
        RefuseAHeadWhoseStoresAreNotTheWorldsOwn(metadata, world);
        return new Save(metadata, world, chunks.Session);
    }

    // The head names the tick so a browser needs no more than the head, and the world carries its own, so a
    // save whose two disagree is refused rather than listed as one tick and loaded as another.
    private static void RefuseAHeadTheWorldDisagreesWith(SaveMetadata metadata, SavedWorld world)
    {
        if (metadata.Tick != world.Tick)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The save's head says the world is at tick {metadata.Tick}, and the world it holds is "
                    + $"at tick {world.Tick}."),
                SaveFormat.TickAt,
                "tick");
        }
    }

    // Each store's version travels in the head and the snapshot carries none, so a version is matched to
    // its store by position. A head and a snapshot that name different stores, or different numbers of them,
    // would therefore run one store's migrations over another store's bytes: refuse the save instead.
    private static void RefuseAHeadWhoseStoresAreNotTheWorldsOwn(SaveMetadata metadata, SavedWorld world)
    {
        var saved = (ISavedWorldState)world;
        if (metadata.Stores.Count != saved.StoreCount)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The save's head names {metadata.Stores.Count} stores and the world it holds has "
                    + $"{saved.StoreCount} stores."),
                metadata.StoresAt,
                "stores");
        }

        for (var at = 0; at < metadata.Stores.Count; at++)
        {
            if (metadata.Stores[at].Id != saved.StoreIdAt(at))
            {
                throw new ByteFormatException(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"The save's head names store '{metadata.Stores[at].Id}' where the world it holds "
                        + $"has store '{saved.StoreIdAt(at)}'."),
                    metadata.StoresAt,
                    "stores");
            }
        }
    }

    // Two passes over the chunks: the first adds up what the snapshot comes to, so the array it is copied
    // into is made at its exact size and nothing grows by doubling while a save of any size is read.
    private static SaveChunks ChunksIn(ref ByteReader reader, int maxChunkBytes)
    {
        var snapshot = new byte[SnapshotBytesIn(reader, maxChunkBytes)];
        var written = 0;
        SaveSession? session = null;
        while (reader.Remaining > 0)
        {
            var kind = reader.ReadByte("chunk kind");
            var bytes = reader.ReadBlock("chunk", maxChunkBytes);
            if (kind == SaveFormat.SnapshotChunk)
            {
                bytes.CopyTo(snapshot.AsSpan(written));
                written += bytes.Length;
            }
            else if (kind == SaveFormat.SessionChunk)
            {
                session = SessionIn(bytes);
            }
        }

        return new SaveChunks(snapshot, session);
    }

    private static int SnapshotBytesIn(ByteReader reader, int maxChunkBytes)
    {
        var bytes = 0;
        while (reader.Remaining > 0)
        {
            var kind = reader.ReadByte("chunk kind");
            var chunk = reader.ReadBlock("chunk", maxChunkBytes);
            if (kind == SaveFormat.SnapshotChunk)
            {
                bytes += chunk.Length;
            }
        }

        return bytes;
    }

    private static SaveSession SessionIn(ReadOnlySpan<byte> bytes)
    {
        var reader = new ByteReader(bytes);
        var slots = reader.ReadCount("slot count", ByteLimits.DefaultCount, sizeof(long));
        var sequences = new long[slots];
        for (var slot = 0; slot < slots; slot++)
        {
            sequences[slot] = reader.ReadInt64("next sequence");
        }

        var turn = reader.ReadBlock("turn", ByteLimits.DefaultBlockBytes);
        var session = new SaveSession(sequences, turn);
        reader.ExpectEnd();
        return session;
    }

    private readonly record struct SaveChunks(byte[] Snapshot, SaveSession? Session);
}
