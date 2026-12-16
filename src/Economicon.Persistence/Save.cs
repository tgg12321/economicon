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
        return TheRestOf(metadata, ref reader, limits);
    }

    /// <summary>
    /// Reads a save that is about to be restored into <paramref name="into"/>. The modules the save names are
    /// judged against the ones that world was built from while only the head has been read, so a save this
    /// world cannot load costs the head of the file and never has its world decompressed.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// The bytes are not a save this build reads, or they are not a save of this world.
    /// </exception>
    internal static Save ReadInto(
        ReadOnlySpan<byte> bytes,
        SaveReadLimits limits,
        World into,
        SaveProgressCounter? progress = null)
    {
        var reader = new ByteReader(bytes);
        var profiler = into.Profiler;
        SaveMetadata metadata;
        using (ZoneOf(profiler, SaveZones.Check))
        {
            metadata = SaveMetadata.ReadFrom(ref reader, limits);
            RefuseASaveOfOtherModules(metadata, into);
        }

        return TheRestOf(metadata, ref reader, limits, progress, profiler);
    }

    private static Save TheRestOf(
        SaveMetadata metadata,
        ref ByteReader reader,
        SaveReadLimits limits,
        SaveProgressCounter? progress = null,
        Profiler? profiler = null)
    {
        SaveChunks chunks;
        using (ZoneOf(profiler, SaveZones.Check))
        {
            chunks = ChunksIn(ref reader, limits, progress);
        }

        SavedWorld world;
        using (ZoneOf(profiler, SaveZones.Decompress))
        {
            world = SavedWorld.ReadFrom(
                new MemoryStream(chunks.Snapshot, writable: false),
                limits.MaxChunkBytes,
                limits.MaxSnapshotBytes);
        }

        using (ZoneOf(profiler, SaveZones.Check))
        {
            RefuseAHeadTheWorldDisagreesWith(metadata, world);
            RefuseAHeadWhoseStoresAreNotTheWorldsOwn(metadata, world);
        }

        return new Save(metadata, world, chunks.Session);
    }

    // A zone of the host's profiler where there is one, and one that records nothing where there is not: Zone
    // is a ref struct, so a load cannot reach for a profiler it may not have with ?. and has to ask here.
    private static Zone ZoneOf(Profiler? profiler, string name) =>
        profiler is null ? default : profiler.OpenZone(name);

    // A save's bytes mean nothing without the modules that made them: a world missing one has not got the
    // stores that module registered, and a world holding one the save has not got would keep whatever it had
    // run into those stores. Every difference goes into one message, both ways round and with both versions
    // where they differ, so a player who moved a save between builds is told everything he has to put right
    // rather than one thing at a time.
    private static void RefuseASaveOfOtherModules(SaveMetadata metadata, World world)
    {
        var differences = new List<string>();
        for (var at = 0; at < metadata.Modules.Count; at++)
        {
            var needed = metadata.Modules[at];
            var held = VersionIn(world, needed.Id);
            if (held is null)
            {
                differences.Add($"'{needed.Id}' {needed.Version} is in the save and not in this world");
            }
            else if (held != needed.Version)
            {
                differences.Add(
                    $"'{needed.Id}' is at {needed.Version} in the save and at {held} in this world");
            }
        }

        for (var order = 0; order < world.ModuleCount; order++)
        {
            var id = world.ModuleIdAt(order);
            if (!Names(metadata.Modules, id))
            {
                differences.Add(
                    $"'{id}' {world.ModuleVersionAt(order)} is in this world and not in the save");
            }
        }

        if (differences.Count > 0)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The save is not of this world's modules: {string.Join("; ", differences)}."),
                metadata.ModulesAt,
                "modules");
        }
    }

    // Walked rather than looked up: a world has a handful of modules, and a save is read once.
    private static ModuleVersion? VersionIn(World world, NamespacedId id)
    {
        for (var order = 0; order < world.ModuleCount; order++)
        {
            if (world.ModuleIdAt(order) == id)
            {
                return world.ModuleVersionAt(order);
            }
        }

        return null;
    }

    private static bool Names(IReadOnlyList<SavedModule> modules, NamespacedId id)
    {
        for (var at = 0; at < modules.Count; at++)
        {
            if (modules[at].Id == id)
            {
                return true;
            }
        }

        return false;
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
    private static SaveChunks ChunksIn(ref ByteReader reader, SaveReadLimits limits, SaveProgressCounter? progress)
    {
        var maxChunkBytes = limits.MaxChunkBytes;
        var counted = SnapshotBytesIn(reader, maxChunkBytes);
        progress?.AlsoHolds(totalBytes: 0, counted.ChunkCount);
        var snapshot = new byte[counted.SnapshotBytes];
        var written = 0;
        SaveSession? session = null;
        while (reader.Remaining > 0)
        {
            var kind = reader.ReadByte("chunk kind");
            var bytes = reader.ReadBlock("chunk", maxChunkBytes);

            // The chunk's bytes were counted as the file was read in, so a chunk taken apart here adds a
            // chunk and no bytes: counting them twice would put the bytes done past the save's own.
            progress?.DidAChunk(bytes: 0);
            if (kind == SaveFormat.SnapshotChunk)
            {
                bytes.CopyTo(snapshot.AsSpan(written));
                written += bytes.Length;
            }
            else if (kind == SaveFormat.SessionChunk)
            {
                session = SessionIn(bytes, limits);
            }
        }

        return new SaveChunks(snapshot, session);
    }

    private static (int SnapshotBytes, int ChunkCount) SnapshotBytesIn(ByteReader reader, int maxChunkBytes)
    {
        var bytes = 0;
        var chunks = 0;
        while (reader.Remaining > 0)
        {
            var kind = reader.ReadByte("chunk kind");
            var chunk = reader.ReadBlock("chunk", maxChunkBytes);
            chunks++;
            if (kind == SaveFormat.SnapshotChunk)
            {
                bytes += chunk.Length;
            }
        }

        return (bytes, chunks);
    }

    private static SaveSession SessionIn(ReadOnlySpan<byte> bytes, SaveReadLimits limits)
    {
        var reader = new ByteReader(bytes);
        var slots = reader.ReadCount("slot count", limits.MaxPlayerSlots, sizeof(long));
        var sequences = new long[slots];
        for (var slot = 0; slot < slots; slot++)
        {
            sequences[slot] = reader.ReadInt64("next sequence");
        }

        var turn = reader.ReadBlock("turn", limits.MaxTurnBytes);
        var session = new SaveSession(sequences, turn);
        var commands = reader.ReadCount(
            "command count", reader.Remaining / SaveFormat.SmallestCommandBytes, SaveFormat.SmallestCommandBytes);
        for (var at = 0; at < commands; at++)
        {
            session.Add(new Command(
                reader.ReadNamespacedId("command type"),
                reader.ReadInt32("command player slot"),
                reader.ReadInt64("command target tick"),
                reader.ReadInt64("command sequence"),
                reader.ReadBlock("command payload", limits.MaxChunkBytes)));
        }

        reader.ExpectEnd();
        return session;
    }

    private readonly record struct SaveChunks(byte[] Snapshot, SaveSession? Session);
}
