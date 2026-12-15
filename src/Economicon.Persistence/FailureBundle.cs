// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using Economicon.Core;

namespace Economicon.Persistence;

/// <summary>
/// A failed run's bundle read back (design section 9): which run failed and how, its replay, the world as it
/// was the tick before the failure, the last of its log and its hash trail. What
/// <see cref="FailureBundleWriter"/> wrote, this reads.
/// </summary>
/// <remarks>
/// A bundle is a file out of a bug report, so it is untrusted input: every number is read with
/// <see cref="ByteReader"/>, every size is judged against the caller's <see cref="FailureBundleReadLimits"/>
/// and against the bytes really there, and a bundle that says anything else - the wrong four opening bytes, a
/// version this build does not read, a chunk cut short - is a <see cref="ByteFormatException"/> and never
/// another exception. A chunk of a kind this build does not know is stepped over, so a later build may add
/// one without raising the format version.
/// </remarks>
public sealed class FailureBundle
{
    // The bytes one read of the input asks for while the bundle is copied in, the size a stream copies in by
    // default (System.IO.Stream.CopyTo).
    private const int CopyChunkBytes = 81920;

    private readonly byte[] _replay;
    private readonly string[] _logLines;
    private readonly ReplayCheckpoint[] _hashTrail;

    private FailureBundle(
        int version,
        int simulationVersion,
        string runId,
        string scenario,
        BundledFailure failure,
        int checkInterval,
        long ticksRun,
        byte[] replay,
        SavedWorld? snapshot,
        string[] logLines,
        long logLineTotal,
        ReplayCheckpoint[] hashTrail,
        ReplayDifference? difference)
    {
        Version = version;
        SimulationVersion = simulationVersion;
        RunId = runId;
        Scenario = scenario;
        Failure = failure;
        CheckInterval = checkInterval;
        TicksRun = ticksRun;
        _replay = replay;
        Snapshot = snapshot;
        _logLines = logLines;
        LogLineTotal = logLineTotal;
        _hashTrail = hashTrail;
        Difference = difference;
    }

    /// <summary>The version of the layout the bundle was written in.</summary>
    public int Version { get; }

    /// <summary>The engine behaviour the run was recorded on.</summary>
    public int SimulationVersion { get; }

    /// <summary>The run's ID, which is the name of the folder it wrote.</summary>
    public string RunId { get; }

    /// <summary>The scenario the run played.</summary>
    public string Scenario { get; }

    /// <summary>The failure the bundle was written for.</summary>
    public BundledFailure Failure { get; }

    /// <summary>
    /// How often the run checked its world's rules: 0 where it checked none, n where it checked every nth
    /// tick. A replay does not record it, so a playback given another interval breaks a rule on another tick
    /// or on none.
    /// </summary>
    public int CheckInterval { get; }

    /// <summary>
    /// How many ticks the run played, the last of them the tick the failure is at.
    /// </summary>
    public long TicksRun { get; }

    /// <summary>
    /// The run's replay, byte for byte the file it wrote: hand it to <see cref="Replay.ReadFrom"/> to run the
    /// failure again.
    /// </summary>
    public ReadOnlyMemory<byte> Replay => _replay;

    /// <summary>
    /// The world as it was at the tick before the failure; null for a bundle written without one.
    /// </summary>
    public SavedWorld? Snapshot { get; }

    /// <summary>The last lines of the run's log, in the order the run wrote them.</summary>
    public IReadOnlyList<string> LogLines => _logLines;

    /// <summary>How many lines the run's log held in all, of which <see cref="LogLines"/> carries the last.</summary>
    public long LogLineTotal { get; }

    /// <summary>The tick and state hash of every checkpoint the run recorded, in tick order.</summary>
    public IReadOnlyList<ReplayCheckpoint> HashTrail => _hashTrail;

    /// <summary>
    /// Where re-simulating the run parted from it, for a bundle whose snapshot is of a world the run never
    /// reached; null where the re-simulation matched the run.
    /// </summary>
    public ReplayDifference? Difference { get; }

    /// <summary>
    /// Reads the whole of <paramref name="input"/> as a failure bundle, within <paramref name="limits"/>.
    /// </summary>
    /// <param name="input">The bundle's bytes, read to their end.</param>
    /// <param name="limits">What this caller's bundle may not exceed.</param>
    /// <exception cref="ByteFormatException">
    /// <paramref name="input"/> is not a bundle this build reads, or passes one of <paramref name="limits"/>.
    /// </exception>
    public static FailureBundle ReadFrom(Stream input, FailureBundleReadLimits limits)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(limits);
        using var whole = WholeOf(input, limits.MaxBundleBytes);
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
                            $"At byte {maxBytes}, reading the failure bundle: it holds more bytes than this "
                            + $"caller's limit of {maxBytes} bytes."),
                        maxBytes,
                        "the failure bundle");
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

    private static FailureBundle Read(ReadOnlySpan<byte> bundle, FailureBundleReadLimits limits)
    {
        var reader = new ByteReader(bundle);
        RefuseWhatIsNotABundle(ref reader);
        var version = reader.ReadByte("format version");
        if (version != FailureBundleFormat.Version)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The failure bundle is of format version {version}, and this build reads version "
                    + $"{FailureBundleFormat.Version}."),
                FailureBundleFormat.Magic.Length,
                "format version");
        }

        var simulationVersion = (int)reader.ReadUInt32("simulation version");
        var runId = reader.ReadText("run ID", limits.MaxTextBytes);
        var scenario = reader.ReadText("scenario", limits.MaxTextBytes);
        var failure = FailureIn(ref reader, limits.MaxTextBytes);
        var logLineTotal = reader.ReadInt64("log lines in all");
        var checkInterval = reader.ReadInt32("check interval");
        var ticksRun = reader.ReadInt64("ticks run");
        var parts = ChunksIn(ref reader, limits);
        return new FailureBundle(
            version,
            simulationVersion,
            runId,
            scenario,
            failure,
            checkInterval,
            ticksRun,
            parts.Replay,
            parts.Snapshot,
            parts.LogLines,
            logLineTotal,
            parts.HashTrail,
            parts.Difference);
    }

    private static void RefuseWhatIsNotABundle(ref ByteReader reader)
    {
        var opening = reader.ReadRawBytes("the opening bytes", FailureBundleFormat.Magic.Length);
        if (!opening.SequenceEqual(FailureBundleFormat.Magic))
        {
            throw new ByteFormatException(
                $"A failure bundle starts with the bytes '{Convert.ToHexString(FailureBundleFormat.Magic)}', "
                + $"and this one starts with '{Convert.ToHexString(opening)}'.",
                0,
                "the opening bytes");
        }
    }

    private static BundledFailure FailureIn(ref ByteReader reader, int maxTextBytes)
    {
        var kind = reader.ReadText("failure kind", maxTextBytes);
        var tick = reader.ReadInt64("failure tick");
        return new BundledFailure(
            kind,
            tick,
            reader.ReadText("failure rule", maxTextBytes),
            reader.ReadText("failure source", maxTextBytes),
            reader.ReadText("failure module", maxTextBytes),
            reader.ReadText("failure message", maxTextBytes));
    }

    private static BundleParts ChunksIn(ref ByteReader reader, FailureBundleReadLimits limits)
    {
        // Measured before anything is held, so each array is made at the size the file's own bytes come to:
        // reading a bundle holds the file and one copy of its replay, never a list growing by doubling.
        var sizes = SizeOfTheChunks(reader, limits.MaxChunkBytes);
        var replay = new byte[sizes.ReplayBytes];
        var snapshot = new byte[sizes.SnapshotBytes];
        var logLines = new string[sizes.LogLineCount];
        var hashTrail = new ReplayCheckpoint[sizes.CheckpointCount];
        var copied = 0;
        var restored = 0;
        var logged = 0;
        var recorded = 0;
        ReplayDifference? difference = null;
        while (reader.Remaining > 0)
        {
            var kind = reader.ReadByte("chunk kind");
            var bytes = reader.ReadBlock("chunk", limits.MaxChunkBytes);
            switch (kind)
            {
                case FailureBundleFormat.ReplayChunk:
                    bytes.CopyTo(replay.AsSpan(copied));
                    copied += bytes.Length;
                    break;
                case FailureBundleFormat.SnapshotChunk:
                    bytes.CopyTo(snapshot.AsSpan(restored));
                    restored += bytes.Length;
                    break;
                case FailureBundleFormat.LogLineChunk:
                    logLines[logged++] = LogLineIn(bytes, limits.MaxChunkBytes);
                    break;
                case FailureBundleFormat.CheckpointChunk:
                    hashTrail[recorded++] = CheckpointIn(bytes);
                    break;
                case FailureBundleFormat.DifferenceChunk:
                    difference = DifferenceIn(bytes);
                    break;
                default:
                    // A kind a later build added: its length said how far to step, so this bundle reads on.
                    break;
            }
        }

        return new BundleParts
        {
            Replay = replay,
            Snapshot = sizes.HasASnapshot ? SavedWorldIn(snapshot, limits) : null,
            LogLines = logLines,
            HashTrail = hashTrail,
            Difference = difference,
        };
    }

    // A pass over a copy of the reader, which leaves the bundle where it was: every chunk is stepped over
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
                case FailureBundleFormat.ReplayChunk:
                    // No sum of lengths can pass the bytes of the file they were read from, so this holds.
                    sizes = sizes with { ReplayBytes = sizes.ReplayBytes + bytes.Length };
                    break;
                case FailureBundleFormat.SnapshotChunk:
                    sizes = sizes with
                    {
                        SnapshotBytes = sizes.SnapshotBytes + bytes.Length,
                        HasASnapshot = true,
                    };
                    break;
                case FailureBundleFormat.LogLineChunk:
                    sizes = sizes with { LogLineCount = sizes.LogLineCount + 1 };
                    break;
                case FailureBundleFormat.CheckpointChunk:
                    sizes = sizes with { CheckpointCount = sizes.CheckpointCount + 1 };
                    break;
                default:
                    break;
            }
        }

        return sizes;
    }

    private static SavedWorld SavedWorldIn(byte[] snapshot, FailureBundleReadLimits limits)
    {
        using var bytes = new MemoryStream(snapshot, writable: false);
        return SavedWorld.ReadFrom(bytes, limits.MaxChunkBytes, limits.MaxSnapshotBytes);
    }

    private static string LogLineIn(ReadOnlySpan<byte> chunk, int maxChunkBytes)
    {
        var reader = new ByteReader(chunk);
        var line = reader.ReadText("log line", maxChunkBytes);
        reader.ExpectEnd();
        return line;
    }

    private static ReplayCheckpoint CheckpointIn(ReadOnlySpan<byte> chunk)
    {
        var reader = new ByteReader(chunk);
        var checkpoint = new ReplayCheckpoint(
            reader.ReadInt64("checkpoint tick"), reader.ReadUInt64("checkpoint hash"));
        reader.ExpectEnd();
        return checkpoint;
    }

    private static ReplayDifference DifferenceIn(ReadOnlySpan<byte> chunk)
    {
        var reader = new ByteReader(chunk);
        var difference = new ReplayDifference(
            reader.ReadInt64("difference tick"),
            reader.ReadUInt64("difference recorded hash"),
            reader.ReadUInt64("difference played hash"));
        reader.ExpectEnd();
        return difference;
    }

    private readonly record struct ChunkSizes(
        int ReplayBytes, int SnapshotBytes, bool HasASnapshot, int LogLineCount, int CheckpointCount);

    private sealed record BundleParts
    {
        internal required byte[] Replay { get; init; }

        internal required SavedWorld? Snapshot { get; init; }

        internal required string[] LogLines { get; init; }

        internal required ReplayCheckpoint[] HashTrail { get; init; }

        internal required ReplayDifference? Difference { get; init; }
    }
}
