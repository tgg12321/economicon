// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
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
public sealed partial class Replay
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
        RefuseAnotherVersion(version);
        var simulationVersion = (int)reader.ReadUInt32("simulation version");
        var modules = ModulesIn(ref reader, limits.MaxModules);
        var content = ContentIn(ref reader, version, modules, limits, replay.Length);
        var inputs = InputsIn(ref reader, replay.Length, limits.MaxWorldInput);
        var chunksAt = replay.Length - reader.Remaining;
        var (commandLog, checkpoints, snapshot) = ChunksIn(ref reader, limits);
        RefuseCheckpointsTheSnapshotHasPassed(snapshot, checkpoints, chunksAt);
        return new Replay(
            version, simulationVersion, modules, content, inputs, commandLog, checkpoints, snapshot);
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
