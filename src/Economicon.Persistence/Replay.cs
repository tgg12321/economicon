// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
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
/// is stepped over, so a later build may add one without raising the format version.
/// </remarks>
public sealed class Replay
{
    // The bytes one read of the input asks for while the replay is copied in, the size a stream copies in by
    // default (System.IO.Stream.CopyTo).
    private const int CopyChunkBytes = 81920;

    private readonly byte[] _commandLog;
    private readonly ReplayModule[] _modules;
    private readonly ReplayCheckpoint[] _checkpoints;

    private Replay(
        int version,
        int simulationVersion,
        ReplayModule[] modules,
        ReplayWorldInputs worldInputs,
        byte[] commandLog,
        ReplayCheckpoint[] checkpoints)
    {
        Version = version;
        SimulationVersion = simulationVersion;
        _modules = modules;
        WorldInputs = worldInputs;
        _commandLog = commandLog;
        _checkpoints = checkpoints;
    }

    /// <summary>The version of the layout the replay was written in.</summary>
    public int Version { get; }

    /// <summary>The engine behaviour the run was recorded on; a replay plays back only on that one.</summary>
    public int SimulationVersion { get; }

    /// <summary>The run's modules with their versions, in the order the replay names them.</summary>
    public IReadOnlyList<ReplayModule> Modules => _modules;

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
        using var whole = WholeOf(input, limits.MaxReplayBytes);
        return Read(whole.GetBuffer().AsSpan(0, (int)whole.Length), limits);
    }

    // The bytes that arrive say where the read stops, never a length the stream reports: a stream that
    // reports none, or reports it wrongly, gets no byte past the limit (design section 8). The limit is
    // weighed here rather than when a section is read, so a file far over it is never held whole in memory.
    private static MemoryStream WholeOf(Stream input, int maxBytes)
    {
        var reported = input.CanSeek ? input.Length : 0;
        var whole = new MemoryStream(reported > 0 && reported <= maxBytes ? (int)reported : 0);
        var chunk = ArrayPool<byte>.Shared.Rent(CopyChunkBytes);
        try
        {
            var total = 0L;
            int read;
            while ((read = input.Read(chunk, 0, chunk.Length)) > 0)
            {
                total += read;
                if (total > maxBytes)
                {
                    throw new ByteFormatException(
                        string.Create(
                            CultureInfo.InvariantCulture,
                            $"At byte {maxBytes}, reading the replay: it holds more bytes than this caller's "
                            + $"limit of {maxBytes} bytes."),
                        maxBytes,
                        "the replay");
                }

                whole.Write(chunk, 0, read);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(chunk);
        }

        return whole;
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
        var inputs = InputsIn(ref reader);
        var (commandLog, checkpoints) = ChunksIn(ref reader, limits.MaxChunkBytes);
        return new Replay(version, simulationVersion, modules, inputs, commandLog, checkpoints);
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

    private static ReplayWorldInputs InputsIn(ref ByteReader reader) =>
        new()
        {
            Seed = new WorldSeed(reader.ReadUInt64("seed")),
            ChunkSize = reader.ReadInt32("chunk size"),
            MaximumLiveEntityIds = reader.ReadInt32("maximum live entity IDs"),
            StartingEntityRows = reader.ReadInt32("starting entity rows"),
            StartingEntityCommands = reader.ReadInt32("starting entity commands"),
            CheckpointInterval = reader.ReadInt32("checkpoint interval"),
            CommandCapacity = reader.ReadInt32("command capacity"),
            CommandPayloadByteCapacity = reader.ReadInt32("command payload byte capacity"),
            CommandPayloadByteLimit = reader.ReadInt32("command payload byte limit"),
            EventCapacity = reader.ReadInt32("event capacity"),
        };

    private static (byte[] CommandLog, ReplayCheckpoint[] Checkpoints) ChunksIn(
        ref ByteReader reader, int maxChunkBytes)
    {
        // Measured before anything is held, so each array is made at the size the file's own bytes come to:
        // reading a replay holds the file and one copy of its command log, never a list growing by doubling.
        var (logBytes, checkpointCount) = SizeOfTheChunks(reader, maxChunkBytes);
        var log = new byte[logBytes];
        var checkpoints = new ReplayCheckpoint[checkpointCount];
        var written = 0;
        var recorded = 0;
        while (reader.Remaining > 0)
        {
            var kind = reader.ReadByte("chunk kind");
            var bytes = reader.ReadBlock("chunk", maxChunkBytes);
            switch (kind)
            {
                case ReplayFormat.CommandLogChunk:
                    bytes.CopyTo(log.AsSpan(written));
                    written += bytes.Length;
                    break;
                case ReplayFormat.CheckpointChunk:
                    checkpoints[recorded++] = CheckpointIn(bytes);
                    break;
                default:
                    // A kind a later build added: its length said how far to step, so this replay reads on.
                    break;
            }
        }

        return (log, checkpoints);
    }

    // A pass over a copy of the reader, which leaves the replay where it was: every chunk is stepped over
    // under the same limits the second pass reads them under, so a chunk no reader accepts is refused here.
    private static (int LogBytes, int CheckpointCount) SizeOfTheChunks(ByteReader counting, int maxChunkBytes)
    {
        var logBytes = 0;
        var checkpoints = 0;
        while (counting.Remaining > 0)
        {
            var kind = counting.ReadByte("chunk kind");
            var bytes = counting.ReadBlock("chunk", maxChunkBytes);
            switch (kind)
            {
                case ReplayFormat.CommandLogChunk:
                    // No sum of lengths can pass the bytes of the file they were read from, so this holds.
                    logBytes += bytes.Length;
                    break;
                case ReplayFormat.CheckpointChunk:
                    checkpoints++;
                    break;
                default:
                    break;
            }
        }

        return (logBytes, checkpoints);
    }

    private static ReplayCheckpoint CheckpointIn(ReadOnlySpan<byte> chunk)
    {
        var reader = new ByteReader(chunk);
        var checkpoint = new ReplayCheckpoint(reader.ReadInt64("checkpoint tick"), reader.ReadUInt64("checkpoint hash"));
        reader.ExpectEnd();
        return checkpoint;
    }
}
