// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// The head of a replay read back: what the file says of itself, the modules and content the run had, and
/// the inputs its world was built from. Every number comes through <see cref="ByteReader"/> and is judged
/// against the caller's <see cref="ReplayReadLimits"/>, because a replay is a file and therefore untrusted
/// input however it was made.
/// </summary>
public sealed partial class Replay
{
    // Two versions, because a replay whose packs brought no code is written at the version that came before
    // the code part and is that replay in every byte (ReplayFormat): this build writes the newer only where
    // there is code to put in it, and reads either.
    private static void RefuseAnotherVersion(byte version)
    {
        if (version is not (ReplayFormat.Version or ReplayFormat.VersionBeforeCode))
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The replay is of format version {version}, and this build reads version "
                    + $"{ReplayFormat.Version} and version {ReplayFormat.VersionBeforeCode}."),
                ReplayFormat.Magic.Length,
                "format version");
        }
    }

    private static void RefuseWhatIsNotAReplay(ref ByteReader reader)
    {
        var opening = reader.ReadRawBytes("the opening bytes", ReplayFormat.Magic.Length);
        if (!opening.SequenceEqual(ReplayFormat.Magic))
        {
            throw new ByteFormatException(
                $"A replay starts with the bytes '{Convert.ToHexString(ReplayFormat.Magic)}', and this one "
                + $"starts with '{Convert.ToHexString(opening)}'.",
                0,
                "the opening bytes");
        }
    }

    private static ReplayModule[] ModulesIn(ref ByteReader reader, int maxModules)
    {
        // A module takes at least its length, one character of text and its three version numbers, and the
        // count is read under the bytes left, so a replay cannot ask for an array larger than itself.
        var count = reader.ReadCount("modules", maxModules, sizeof(uint) + 1 + (3 * sizeof(int)));
        var modules = new ReplayModule[count];
        for (var i = 0; i < count; i++)
        {
            var id = reader.ReadNamespacedId("module");
            var major = reader.ReadInt32("module version major");
            var minor = reader.ReadInt32("module version minor");
            var patch = reader.ReadInt32("module version patch");
            modules[i] = new ReplayModule(id, new ModuleVersion(major, minor, patch));
        }

        return modules;
    }

    // The packs, the code they brought and the hash over their defs, which with the modules already read
    // make up the fingerprint of the content the run had. The module list is the one the world is built
    // from, so there is one list of modules in a replay and not two that could disagree.
    private static ContentFingerprint ContentIn(
        ref ByteReader reader,
        byte version,
        ReplayModule[] modules,
        ReplayReadLimits limits,
        int replayBytes)
    {
        // A pack takes at least its length, one character of its ID and its three version numbers.
        var count = reader.ReadCount("packs", limits.MaxPacks, sizeof(uint) + 1 + (3 * sizeof(int)));
        var packs = new FingerprintedPack[count];
        for (var pack = 0; pack < count; pack++)
        {
            var idAt = replayBytes - reader.Remaining;
            var id = reader.ReadPackId("pack");
            var major = reader.ReadVersionPart("pack version major", PackVersion.MaxPart);
            var minor = reader.ReadVersionPart("pack version minor", PackVersion.MaxPart);
            var patch = reader.ReadVersionPart("pack version patch", PackVersion.MaxPart);
            RefuseAPackNamedTwice(packs, pack, id, idAt);
            packs[pack] = new FingerprintedPack(id, new PackVersion(major, minor, patch));
        }

        var code = version == ReplayFormat.Version ? CodeIn(ref reader, limits.MaxCodeFiles) : [];
        var contentHash = reader.ReadUInt64("content hash");
        var fingerprinted = new FingerprintedModule[modules.Length];
        for (var module = 0; module < modules.Length; module++)
        {
            fingerprinted[module] = new FingerprintedModule(modules[module].Id, modules[module].Version);
        }

        return ContentFingerprint.Of(packs, fingerprinted, code, contentHash);
    }

    // Every assembly the run's packs brought, with the hash of the bytes it was loaded from: what tells one
    // build of a mod from another under the same version.
    private static FingerprintedCode[] CodeIn(ref ByteReader reader, int maxFiles)
    {
        // A file takes at least its pack's length and one character, its own length and one character, and
        // its hash, and the count is read under the bytes left, so a replay cannot ask for an array larger
        // than itself.
        var count = reader.ReadCount("pack code", maxFiles, (2 * (sizeof(uint) + 1)) + sizeof(ulong));
        var code = new FingerprintedCode[count];
        for (var at = 0; at < count; at++)
        {
            code[at] = new FingerprintedCode(
                reader.ReadPackId("pack code pack"),

                // Bounded by the head it is written in: the path is named and compared, never opened, so
                // what a reader owes it is a length it cannot grow past and valid text.
                reader.ReadText("pack code file", ReplayFormat.HeadByteLimit),
                reader.ReadUInt64("pack code hash"));
        }

        return code;
    }

    /// <summary>
    /// A load refuses two packs of one name, so a head naming one twice was not written by a load: the file
    /// is refused here rather than played, which keeps every list the fingerprint comparison sees one pack
    /// per name.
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
                        $"A replay names pack '{id}' twice, at positions {earlier + 1} and {read + 1}, "
                        + $"and a load holds one pack of a name."),
                    idAt,
                    "pack");
            }
        }
    }

    // Read in the order the head holds them, each within the bounds a world can be built at: a value outside
    // them is the replay's fault, and a reader of untrusted bytes answers for it here rather than letting a
    // playback hand it to a constructor that throws something else.
    private static ReplayWorldInputs InputsIn(ref ByteReader reader, int replayBytes, int mostOfAnInput) =>
        new()
        {
            Seed = new WorldSeed(reader.ReadUInt64("seed")),
            ChunkSize = WorldInputIn(ref reader, replayBytes, "chunk size", OneAtLeast, mostOfAnInput),
            MaximumLiveEntityIds = WorldInputIn(
                ref reader, replayBytes, "maximum live entity IDs", OneAtLeast, mostOfAnInput),
            StartingEntityRows = WorldInputIn(
                ref reader, replayBytes, "starting entity rows", NoneAtLeast, mostOfAnInput),
            StartingEntityCommands = WorldInputIn(
                ref reader, replayBytes, "starting entity commands", NoneAtLeast, mostOfAnInput),
            CheckpointInterval = WorldInputIn(
                ref reader, replayBytes, "checkpoint interval", OneAtLeast, mostOfAnInput),
            CommandCapacity = WorldInputIn(
                ref reader, replayBytes, "command capacity", NoneAtLeast, mostOfAnInput),
            CommandPayloadByteCapacity = WorldInputIn(
                ref reader, replayBytes, "command payload byte capacity", NoneAtLeast, mostOfAnInput),
            CommandPayloadByteLimit = WorldInputIn(
                ref reader, replayBytes, "command payload byte limit", NoneAtLeast, mostOfAnInput),
            EventCapacity = WorldInputIn(
                ref reader, replayBytes, "event capacity", NoneAtLeast, mostOfAnInput),
            DefCount = WorldInputIn(
                ref reader, replayBytes, "def count", NoneAtLeast, mostOfAnInput),
        };

    private static int WorldInputIn(
        ref ByteReader reader, int replayBytes, string what, int least, int most)
    {
        // ByteReader counts what is left rather than where it is, and the refusal names the byte the value
        // starts at, which is where the reader stood before it was read.
        var at = replayBytes - reader.Remaining;
        var value = reader.ReadInt32(what);
        if (value < least || value > most)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"At byte {at}, reading the replay's {what}: a world is built with a {what} of {least} "
                    + $"to {most}, found {value}."),
                at,
                what);
        }

        return value;
    }
}
