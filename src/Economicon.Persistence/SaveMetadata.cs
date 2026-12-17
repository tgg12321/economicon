// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// What a save says about itself before any of its world is read (<see cref="SaveFormat"/>): what built the
/// world, what a build has to have to load it, and where in the run it was taken. This is what a save
/// browser lists, so reading it costs the head of the file and nothing more.
/// </summary>
public sealed class SaveMetadata
{
    private SaveMetadata(
        int formatVersion,
        uint simulationVersion,
        long tick,
        byte[] contentFingerprint,
        int packCount,
        SavedModule[] modules,
        SavedStoreVersion[] stores,
        int modulesAt,
        int storesAt)
    {
        FormatVersion = formatVersion;
        SimulationVersion = simulationVersion;
        Tick = tick;
        ContentFingerprint = contentFingerprint;
        PackCount = packCount;
        Modules = modules;
        Stores = stores;
        ModulesAt = modulesAt;
        StoresAt = storesAt;
    }

    /// <summary>The version of the layout the save was written in.</summary>
    public int FormatVersion { get; }

    /// <summary>The engine behaviour the world was saved on.</summary>
    public uint SimulationVersion { get; }

    /// <summary>The tick the world was at when it was saved.</summary>
    public long Tick { get; }

    /// <summary>The fingerprint of the content the world was built from; empty until M3 computes one.</summary>
    public ReadOnlyMemory<byte> ContentFingerprint { get; }

    /// <summary>How many content packs the save names; 0 until M3 loads packs.</summary>
    public int PackCount { get; }

    /// <summary>The world's modules with their versions, in registration order.</summary>
    public IReadOnlyList<SavedModule> Modules { get; }

    /// <summary>The world's stores with their versions, in the world's own store order.</summary>
    public IReadOnlyList<SavedStoreVersion> Stores { get; }

    /// <summary>Which byte of the save the module list starts at, for a refusal that says where.</summary>
    internal int ModulesAt { get; }

    /// <summary>Which byte of the save the store list starts at, for a refusal that says where.</summary>
    internal int StoresAt { get; }

    /// <summary>
    /// Reads the head of a save. Every number is bounds-checked against <paramref name="limits"/> and
    /// against the bytes really there, so bytes that are not a save of this version are refused rather than
    /// read as one.
    /// </summary>
    /// <exception cref="ByteFormatException">The bytes are not the head of a save this build reads.</exception>
    internal static SaveMetadata ReadFrom(ref ByteReader reader, SaveReadLimits limits)
    {
        var bytesBeforeTheHead = reader.Remaining;
        RefuseWhatIsNotASave(ref reader);
        var formatVersion = reader.ReadByte("format version");
        RefuseAnotherVersion(formatVersion);
        var simulationVersion = reader.ReadUInt32("simulation version");
        RefuseAnotherSimulationVersion(simulationVersion);
        var tick = reader.ReadInt64("tick");
        var fingerprint = reader.ReadBlock("content fingerprint", limits.MaxFingerprintBytes).ToArray();
        var packCount = reader.ReadCount("pack count", limit: 0, smallestElementSize: 1);
        var modulesAt = bytesBeforeTheHead - reader.Remaining;
        var modules = ModulesIn(ref reader, limits.MaxModules);
        var storesAt = bytesBeforeTheHead - reader.Remaining;
        var stores = StoresIn(ref reader, limits.MaxStores);
        return new SaveMetadata(
            formatVersion,
            simulationVersion,
            tick,
            fingerprint,
            packCount,
            modules,
            stores,
            modulesAt,
            storesAt);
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

    private static void RefuseAnotherSimulationVersion(uint simulationVersion)
    {
        if (simulationVersion != EngineInfo.SimulationVersion)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The save is of simulation version {simulationVersion}, and this build reads version "
                    + $"{EngineInfo.SimulationVersion}."),
                SaveFormat.Magic.Length + sizeof(byte),
                "simulation version");
        }
    }

    private static SavedModule[] ModulesIn(ref ByteReader reader, int limit)
    {
        var count = reader.ReadCount("modules", limit, sizeof(uint) + 1 + (3 * sizeof(int)));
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

    private static SavedStoreVersion[] StoresIn(ref ByteReader reader, int limit)
    {
        var count = reader.ReadCount("stores", limit, sizeof(uint) + 1 + sizeof(int));
        var stores = new SavedStoreVersion[count];
        for (var at = 0; at < count; at++)
        {
            var id = reader.ReadNamespacedId("store");
            stores[at] = new SavedStoreVersion(id, reader.ReadInt32("store version"));
        }

        return stores;
    }
}
