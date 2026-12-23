// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// A recorded run read back (design section 6): what the world was built from, which engine behaviour and
/// which modules recorded it, the command log of every tick and the state hash of every checkpoint tick.
/// What <see cref="ReplayWriter"/> wrote, this reads.
/// </summary>
/// <remarks>
/// A replay is a file, so it is untrusted input however it was made: every number is read with
/// <see cref="ByteReader"/>, every size is judged against the caller's <see cref="ReplayReadLimits"/> and
/// against the bytes really there, and a replay that says anything else - the wrong four opening bytes, a
/// version this build does not read, a chunk cut short, bytes after the last chunk - is a
/// <see cref="ByteFormatException"/> and never another exception. A chunk of a kind this build does not know
/// is stepped over, so a later build may add one without raising the format version. A replay whose start is
/// a snapshot carries it the same way, and it is read back here as the saved world it restores from, so a
/// replay in hand has had every byte it holds checked.
/// </remarks>
public sealed class Replay
{
    // What a world input a world cannot be built without is at least, and what one it can do without is:
    // the floors Economicon.Sim.WorldBuilder.Build refuses a world for.
    private const int OneAtLeast = 1;

    private const int NoneAtLeast = 0;

    private readonly byte[] _commandLog;
    private readonly ReplayModule[] _modules;
    private readonly ReplayCheckpoint[] _checkpoints;

    private Replay(
        int version,
        int simulationVersion,
        ReplayModule[] modules,
        ContentFingerprint content,
        ReplayWorldInputs worldInputs,
        byte[] commandLog,
        ReplayCheckpoint[] checkpoints,
        SavedWorld? snapshot)
    {
        Version = version;
        SimulationVersion = simulationVersion;
        _modules = modules;
        Content = content;
        WorldInputs = worldInputs;
        _commandLog = commandLog;
        _checkpoints = checkpoints;
        Snapshot = snapshot;
    }

    /// <summary>The version of the layout the replay was written in.</summary>
    public int Version { get; }

    /// <summary>The engine behaviour the run was recorded on; a replay plays back only on that one.</summary>
    public int SimulationVersion { get; }

    /// <summary>The run's modules with their versions, in the order the replay names them.</summary>
    public IReadOnlyList<ReplayModule> Modules => _modules;

    /// <summary>
    /// The content the run read, as the fingerprint of it: the packs and the hash over their defs from the
    /// head's own fields, and the modules from <see cref="Modules"/>, which is the fingerprint's third part.
    /// A playback whose content fingerprints differently is refused.
    /// </summary>
    public ContentFingerprint Content { get; }

    /// <summary>What the run's world was built from.</summary>
    public ReplayWorldInputs WorldInputs { get; }

    /// <summary>
    /// The run's command log, the bytes a run writes to its own <c>commands.ecmd</c>: hand them to
    /// <see cref="CommandLogReader"/> to read the commands back.
    /// </summary>
    public ReadOnlyMemory<byte> CommandLog => _commandLog;

    /// <summary>The tick and state hash of every checkpoint, in the order the run recorded them.</summary>
    public IReadOnlyList<ReplayCheckpoint> Checkpoints => _checkpoints;

    /// <summary>
    /// The state the run began from, for a run recorded from a world already at a tick; null for a run
    /// recorded from its seed, which begins at tick zero. Its <see cref="SavedWorld.Tick"/> is the first tick
    /// the replay records, and the ticks before it are not in the replay at all.
    /// </summary>
    public SavedWorld? Snapshot { get; }

    /// <summary>
    /// Reads the whole of <paramref name="input"/> as a replay, within <paramref name="limits"/>.
    /// </summary>
    /// <param name="input">The replay's bytes, read to their end.</param>
    /// <param name="limits">
    /// What this caller's replay may not exceed. The limits are the caller's, not this build's, so a host
    /// reading a replay from somewhere it trusts less can hand over tighter numbers.
    /// </param>
    /// <exception cref="ByteFormatException">
    /// <paramref name="input"/> is not a replay this build reads, or passes one of
    /// <paramref name="limits"/>.
    /// </exception>
    public static Replay ReadFrom(Stream input, ReplayReadLimits limits)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(limits);
        using var whole = WholeFile.Of(input, limits.MaxReplayBytes, "the replay");
        return Read(whole.GetBuffer().AsSpan(0, (int)whole.Length), limits);
    }

    private static Replay Read(ReadOnlySpan<byte> replay, ReplayReadLimits limits)
    {
        var reader = new ByteReader(replay);
        RefuseWhatIsNotAReplay(ref reader);
        var version = reader.ReadByte("format version");
        if (version != ReplayFormat.Version)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The replay is of format version {version}, and this build reads version "
                    + $"{ReplayFormat.Version}."),
                ReplayFormat.Magic.Length,
                "format version");
        }

        var simulationVersion = (int)reader.ReadUInt32("simulation version");
        var modules = ModulesIn(ref reader, limits.MaxModules);
        var content = ContentIn(ref reader, modules, limits.MaxPacks, replay.Length);
        var inputs = InputsIn(ref reader, replay.Length, limits.MaxWorldInput);
        var chunksAt = replay.Length - reader.Remaining;
        var (commandLog, checkpoints, snapshot) = ChunksIn(ref reader, limits);
        RefuseCheckpointsTheSnapshotHasPassed(snapshot, checkpoints, chunksAt);
        return new Replay(
            version, simulationVersion, modules, content, inputs, commandLog, checkpoints, snapshot);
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

    // The packs and the hash over their defs, which with the modules already read make up the fingerprint
    // of the content the run had. The module list is the one the world is built from, so there is one list
    // of modules in a replay and not two that could disagree.
    private static ContentFingerprint ContentIn(
        ref ByteReader reader, ReplayModule[] modules, int maxPacks, int replayBytes)
    {
        // A pack takes at least its length, one character of its ID and its three version numbers.
        var count = reader.ReadCount("packs", maxPacks, sizeof(uint) + 1 + (3 * sizeof(int)));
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

        var contentHash = reader.ReadUInt64("content hash");
        var fingerprinted = new FingerprintedModule[modules.Length];
        for (var module = 0; module < modules.Length; module++)
        {
            fingerprinted[module] = new FingerprintedModule(modules[module].Id, modules[module].Version);
        }

        return ContentFingerprint.Of(packs, fingerprinted, [], contentHash);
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

    private static (byte[] CommandLog, ReplayCheckpoint[] Checkpoints, SavedWorld? Snapshot) ChunksIn(
        ref ByteReader reader, ReplayReadLimits limits)
    {
        // Measured before anything is held, so each array is made at the size the file's own bytes come to:
        // reading a replay holds the file and one copy of its command log, never a list growing by doubling.
        var sizes = SizeOfTheChunks(reader, limits.MaxChunkBytes);
        var log = new byte[sizes.LogBytes];
        var checkpoints = new ReplayCheckpoint[sizes.CheckpointCount];
        var snapshot = new byte[sizes.SnapshotBytes];
        var written = 0;
        var recorded = 0;
        var restored = 0;
        while (reader.Remaining > 0)
        {
            var kind = reader.ReadByte("chunk kind");
            var bytes = reader.ReadBlock("chunk", limits.MaxChunkBytes);
            switch (kind)
            {
                case ReplayFormat.CommandLogChunk:
                    bytes.CopyTo(log.AsSpan(written));
                    written += bytes.Length;
                    break;
                case ReplayFormat.CheckpointChunk:
                    checkpoints[recorded++] = CheckpointIn(bytes);
                    break;
                case ReplayFormat.SnapshotChunk:
                    bytes.CopyTo(snapshot.AsSpan(restored));
                    restored += bytes.Length;
                    break;
                default:
                    // A kind a later build added: its length said how far to step, so this replay reads on.
                    break;
            }
        }

        return (log, checkpoints, sizes.HasASnapshot ? SavedWorldIn(snapshot, limits) : null);
    }

    // A pass over a copy of the reader, which leaves the replay where it was: every chunk is stepped over
    // under the same limits the second pass reads them under, so a chunk no reader accepts is refused here.
    private static ChunkSizes SizeOfTheChunks(ByteReader counting, int maxChunkBytes)
    {
        var sizes = new ChunkSizes();
        while (counting.Remaining > 0)
        {
            var kind = counting.ReadByte("chunk kind");
            var bytes = counting.ReadBlock("chunk", maxChunkBytes);
            switch (kind)
            {
                case ReplayFormat.CommandLogChunk:
                    // No sum of lengths can pass the bytes of the file they were read from, so this holds.
                    sizes = sizes with { LogBytes = sizes.LogBytes + bytes.Length };
                    break;
                case ReplayFormat.CheckpointChunk:
                    sizes = sizes with { CheckpointCount = sizes.CheckpointCount + 1 };
                    break;
                case ReplayFormat.SnapshotChunk:
                    sizes = sizes with
                    {
                        SnapshotBytes = sizes.SnapshotBytes + bytes.Length,
                        HasASnapshot = true,
                    };
                    break;
                default:
                    break;
            }
        }

        return sizes;
    }

    // The snapshot's chunks joined back into its own bytes, read as a saved world here and not later: a
    // replay is checked where it is read, so a caller holding one holds a start that restores or nothing.
    private static SavedWorld SavedWorldIn(byte[] snapshot, ReplayReadLimits limits)
    {
        using var bytes = new MemoryStream(snapshot, writable: false);
        return SavedWorld.ReadFrom(bytes, limits.MaxChunkBytes, limits.MaxSnapshotBytes);
    }

    // A replay whose first checkpoint is of a tick its snapshot has already run could never compare that
    // checkpoint, and a playback that compares nothing differs from nothing: it would read as a pass.
    private static void RefuseCheckpointsTheSnapshotHasPassed(
        SavedWorld? snapshot, ReplayCheckpoint[] checkpoints, int at)
    {
        if (snapshot is null || checkpoints.Length == 0 || checkpoints[0].Tick >= snapshot.Tick)
        {
            return;
        }

        throw new ByteFormatException(
            string.Create(
                CultureInfo.InvariantCulture,
                $"At byte {at}, reading the replay's chunks: it starts from a snapshot of tick "
                + $"{snapshot.Tick} and its first checkpoint is of tick {checkpoints[0].Tick}, which a "
                + $"playback from that snapshot has already passed."),
            at,
            "checkpoint tick");
    }

    private static ReplayCheckpoint CheckpointIn(ReadOnlySpan<byte> chunk)
    {
        var reader = new ByteReader(chunk);
        var checkpoint = new ReplayCheckpoint(reader.ReadInt64("checkpoint tick"), reader.ReadUInt64("checkpoint hash"));
        reader.ExpectEnd();
        return checkpoint;
    }

    private readonly record struct ChunkSizes(
        int LogBytes, int CheckpointCount, int SnapshotBytes, bool HasASnapshot);
}
