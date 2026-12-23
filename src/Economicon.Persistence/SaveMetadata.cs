// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Globalization;
using Economicon.Content;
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
        ContentFingerprint? content,
        SavedModule[] modules,
        SavedStoreVersion[] stores,
        int modulesAt,
        int storesAt)
    {
        FormatVersion = formatVersion;
        SimulationVersion = simulationVersion;
        Tick = tick;
        Content = content;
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

    /// <summary>
    /// The fingerprint of the content the world was built from: every pack it loaded with its version, in
    /// load order, the code those packs brought, the hash over their defs, and the modules below. Null for a
    /// save written by a host that fingerprints no content, which is what every save written before a build
    /// computed one holds.
    /// </summary>
    public ContentFingerprint? Content { get; }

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
        var fingerprintAt = bytesBeforeTheHead - reader.Remaining;
        var contentHash = ContentHashIn(ref reader, limits.MaxFingerprintBytes, fingerprintAt);
        var packs = PacksIn(ref reader, limits.MaxPacks, bytesBeforeTheHead);
        RefusePacksWithNoFingerprint(contentHash, packs, fingerprintAt);
        var code = formatVersion == SaveFormat.Version
            ? CodeIn(ref reader, limits.MaxCodeFiles)
            : [];
        var modulesAt = bytesBeforeTheHead - reader.Remaining;
        var modules = ModulesIn(ref reader, limits.MaxModules);
        var storesAt = bytesBeforeTheHead - reader.Remaining;
        var stores = StoresIn(ref reader, limits.MaxStores);
        return new SaveMetadata(
            formatVersion,
            simulationVersion,
            tick,
            FingerprintOf(contentHash, packs, code, modules),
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

    // Two versions, because a save whose packs brought no code is written at the version that came before
    // the code part and is that save in every byte (SaveFormat): this build writes the newer only where
    // there is code to put in it, and reads either.
    private static void RefuseAnotherVersion(byte formatVersion)
    {
        if (formatVersion is not (SaveFormat.Version or SaveFormat.VersionBeforeCode))
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The save is of format version {formatVersion}, and this build reads version "
                    + $"{SaveFormat.Version} and version {SaveFormat.VersionBeforeCode}."),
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

    // The hash over the defs of the content the world was built from, in the one block of a head whose
    // length its own bytes choose. No bytes means a save that names no content: that is what a host which
    // fingerprints nothing writes, and what every save written before a build computed one holds.
    private static ulong? ContentHashIn(ref ByteReader reader, int maxBytes, int fingerprintAt)
    {
        var fingerprint = reader.ReadBlock("content fingerprint", maxBytes);
        if (fingerprint.IsEmpty)
        {
            return null;
        }

        if (fingerprint.Length != sizeof(ulong))
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The save's content fingerprint is {fingerprint.Length} bytes, and this build "
                    + $"fingerprints content as a hash of {sizeof(ulong)} bytes."),
                fingerprintAt,
                "content fingerprint");
        }

        return BinaryPrimitives.ReadUInt64LittleEndian(fingerprint);
    }

    // Every pack the world was built from, with its version, in load order. A save browser says which packs
    // a save needs before any of its world is read, so the list is bytes of the head and not something only
    // a content load recovers.
    private static FingerprintedPack[] PacksIn(ref ByteReader reader, int maxPacks, int bytesBeforeTheHead)
    {
        // A pack takes at least its length, one character of its ID and its three version numbers, and the
        // count is read under the bytes left, so a save cannot ask for an array larger than itself.
        var count = reader.ReadCount("packs", maxPacks, sizeof(uint) + 1 + (3 * sizeof(int)));
        var packs = new FingerprintedPack[count];
        for (var at = 0; at < count; at++)
        {
            var idAt = bytesBeforeTheHead - reader.Remaining;
            var id = reader.ReadPackId("pack");
            var version = new PackVersion(
                reader.ReadVersionPart("pack version major", PackVersion.MaxPart),
                reader.ReadVersionPart("pack version minor", PackVersion.MaxPart),
                reader.ReadVersionPart("pack version patch", PackVersion.MaxPart));
            RefuseAPackNamedTwice(packs, at, id, idAt);
            packs[at] = new FingerprintedPack(id, version);
        }

        return packs;
    }

    /// <summary>
    /// A load refuses two packs of one name, so a head naming one twice was not written by a load: the save
    /// is refused here rather than listed, which keeps every pack list a fingerprint comparison sees one
    /// pack per name.
    /// </summary>
    private static void RefuseAPackNamedTwice(FingerprintedPack[] packs, int read, string id, int idAt)
    {
        for (var earlier = 0; earlier < read; earlier++)
        {
            if (string.Equals(packs[earlier].Id, id, StringComparison.Ordinal))
            {
                throw new ByteFormatException(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"The save names pack '{id}' twice, at positions {earlier + 1} and {read + 1}, and "
                        + $"a load holds one pack of a name."),
                    idAt,
                    "pack");
            }
        }
    }

    // The pack list and the hash over their defs are written together, so a head with packs and no hash is
    // not a fingerprint any save writes: it is refused rather than read as a save of no content that
    // happens to name packs.
    private static void RefusePacksWithNoFingerprint(
        ulong? contentHash, FingerprintedPack[] packs, int fingerprintAt)
    {
        if (contentHash is null && packs.Length > 0)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The save names {packs.Length} content packs and no content fingerprint, and a save "
                    + $"written over packs holds the hash over their defs."),
                fingerprintAt,
                "content fingerprint");
        }
    }

    // Every assembly a pack of the run brought, with the hash of the bytes it was loaded from. A mod rebuilt
    // under its old version is a save of the same packs, modules and defs and of other code, so this is the
    // part that tells one build of a player's mod folder from another.
    private static FingerprintedCode[] CodeIn(ref ByteReader reader, int maxFiles)
    {
        // A file takes at least its pack's length and one character, its own length and one character, and
        // its hash, and the count is read under the bytes left, so a save cannot ask for an array larger
        // than itself.
        var count = reader.ReadCount("pack code", maxFiles, (2 * (sizeof(uint) + 1)) + sizeof(ulong));
        var code = new FingerprintedCode[count];
        for (var at = 0; at < count; at++)
        {
            code[at] = new FingerprintedCode(
                reader.ReadPackId("pack code pack"),

                // Bounded by the head it is written in: the path is named and compared, never opened, so
                // what a reader owes it is a length it cannot grow past and valid text.
                reader.ReadText("pack code file", SaveFormat.HeadByteLimit),
                reader.ReadUInt64("pack code hash"));
        }

        return code;
    }

    // The fingerprint's third part is the module list the head already holds, so a save carries one list of
    // modules and never two that could disagree, and the value is recomputed from the parts on the way out.
    private static ContentFingerprint? FingerprintOf(
        ulong? contentHash, FingerprintedPack[] packs, FingerprintedCode[] code, SavedModule[] modules)
    {
        if (contentHash is not { } hash)
        {
            return null;
        }

        var fingerprinted = new FingerprintedModule[modules.Length];
        for (var at = 0; at < modules.Length; at++)
        {
            fingerprinted[at] = new FingerprintedModule(modules[at].Id, modules[at].Version);
        }

        return ContentFingerprint.Of(packs, fingerprinted, code, hash);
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
