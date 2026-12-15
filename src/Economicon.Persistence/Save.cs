// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// A save read back from its bytes (<see cref="SaveFormat"/>): what the world was built from, the world
/// itself, and the state of the session that was playing it.
/// </summary>
internal sealed class Save
{
    private Save(
        int formatVersion,
        uint simulationVersion,
        byte[] contentFingerprint,
        int packCount,
        SavedModule[] modules,
        SavedStoreVersion[] stores,
        SavedWorld world,
        SaveSession? session)
    {
        FormatVersion = formatVersion;
        SimulationVersion = simulationVersion;
        ContentFingerprint = contentFingerprint;
        PackCount = packCount;
        Modules = modules;
        Stores = stores;
        World = world;
        Session = session;
    }

    /// <summary>The version of the layout the save was written in.</summary>
    internal int FormatVersion { get; }

    /// <summary>The engine behaviour the world was saved on.</summary>
    internal uint SimulationVersion { get; }

    /// <summary>The fingerprint of the content the world was built from; empty until M3 computes one.</summary>
    internal ReadOnlyMemory<byte> ContentFingerprint { get; }

    /// <summary>How many content packs the save names; 0 until M3 loads packs.</summary>
    internal int PackCount { get; }

    /// <summary>The world's modules with their versions, in registration order.</summary>
    internal IReadOnlyList<SavedModule> Modules { get; }

    /// <summary>The world's stores with their versions, in the world's own store order.</summary>
    internal IReadOnlyList<SavedStoreVersion> Stores { get; }

    /// <summary>The world the save holds, read from the snapshot bytes the save carries.</summary>
    internal SavedWorld World { get; }

    /// <summary>The session that was playing the world, where the save holds one.</summary>
    internal SaveSession? Session { get; }

    /// <summary>
    /// Reads a save from <paramref name="bytes"/>. Every number is bounds-checked, so bytes that are not a
    /// save of this version are refused rather than read as one.
    /// </summary>
    /// <exception cref="ByteFormatException">The bytes are not a save this build reads.</exception>
    internal static Save Read(ReadOnlySpan<byte> bytes, int maxChunkBytes, int maxUncompressedBytes)
    {
        var reader = new ByteReader(bytes);
        RefuseWhatIsNotASave(ref reader);
        var formatVersion = reader.ReadByte("format version");
        RefuseAnotherVersion(formatVersion);
        var simulationVersion = reader.ReadUInt32("simulation version");
        var fingerprint = reader.ReadBlock("content fingerprint", ByteLimits.DefaultBlockBytes).ToArray();
        var packCount = reader.ReadCount("pack count", limit: 0, smallestElementSize: 1);
        var modules = ModulesIn(ref reader);
        var stores = StoresIn(ref reader);
        var chunks = ChunksIn(ref reader, maxChunkBytes);
        var world = SavedWorld.ReadFrom(
            new MemoryStream(chunks.Snapshot, writable: false),
            maxChunkBytes,
            maxUncompressedBytes);
        return new Save(
            formatVersion,
            simulationVersion,
            fingerprint,
            packCount,
            modules,
            stores,
            world,
            chunks.Session);
    }

    private static void RefuseWhatIsNotASave(ref ByteReader reader)
    {
        var magic = reader.ReadRawBytes("the opening bytes", SaveFormat.Magic.Length);
        if (!magic.SequenceEqual(SaveFormat.Magic))
        {
            throw new ByteFormatException(
                $"A save starts with the bytes '{Convert.ToHexString(SaveFormat.Magic)}', and this one "
                + $"starts with '{Convert.ToHexString(magic)}'.",
                0,
                "the opening bytes");
        }
    }

    private static void RefuseAnotherVersion(byte formatVersion)
    {
        if (formatVersion != SaveFormat.Version)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The save is of format version {formatVersion}, and this build reads version "
                    + $"{SaveFormat.Version}."),
                SaveFormat.Magic.Length,
                "format version");
        }
    }

    private static SavedModule[] ModulesIn(ref ByteReader reader)
    {
        var count = reader.ReadCount("modules", ByteLimits.DefaultCount, sizeof(uint) + 1 + (3 * sizeof(int)));
        var modules = new SavedModule[count];
        for (var at = 0; at < count; at++)
        {
            var id = reader.ReadNamespacedId("module");
            var version = new ModuleVersion(
                reader.ReadInt32("module version major"),
                reader.ReadInt32("module version minor"),
                reader.ReadInt32("module version patch"));
            modules[at] = new SavedModule(id, version);
        }

        return modules;
    }

    private static SavedStoreVersion[] StoresIn(ref ByteReader reader)
    {
        var count = reader.ReadCount("stores", ByteLimits.DefaultCount, sizeof(uint) + 1 + sizeof(int));
        var stores = new SavedStoreVersion[count];
        for (var at = 0; at < count; at++)
        {
            var id = reader.ReadNamespacedId("store");
            stores[at] = new SavedStoreVersion(id, reader.ReadInt32("store version"));
        }

        return stores;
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
