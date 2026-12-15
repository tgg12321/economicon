// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using Economicon.Core;

namespace Economicon.Persistence;

/// <summary>
/// Reading the bytes of a failure bundle: the file taken in whole within the caller's limits, its head, and
/// the stream of chunks the parts of a bundle travel in.
/// </summary>
/// <remarks>
/// A bundle is a file out of a bug report, so every read here treats it as untrusted: see the remarks on
/// <see cref="FailureBundle"/> for what that means.
/// </remarks>
public sealed partial class FailureBundle
{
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
        RefuseAHeadAtOddsWithItself(failure, ticksRun, bundle.Length - reader.Remaining);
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

    /// <summary>
    /// Refuses a head whose numbers describe no run the bundle could carry, before a chunk of it is read.
    /// The head travels beside the run rather than inside it, so a bundle out of a bug report can name a
    /// failing tick the run never reached, and a reader that believes it re-simulates ticks that were never
    /// recorded. The rules below are what the writer always holds to: neither number is negative, a failure
    /// is at a tick the run reached, and a broken rule or an engine error is at the tick the run stopped in,
    /// because a failure of that kind is what stopped it. A failed claim is the exception: it does not stop
    /// the run, so its tick can be any tick the run reached.
    /// </summary>
    private static void RefuseAHeadAtOddsWithItself(BundledFailure failure, long ticksRun, int headEnd)
    {
        if (failure.Tick < 0)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The failure bundle's failure tick is {failure.Tick}, and a run has no tick before 0."),
                headEnd,
                "failure tick");
        }

        if (ticksRun < 0)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The failure bundle says the run ran {ticksRun} ticks, which is no run."),
                headEnd,
                "ticks run");
        }

        if (failure.Tick > ticksRun)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The failure bundle's failure tick is {failure.Tick}, and it says the run ran "
                    + $"{ticksRun} ticks, so the run never reached that tick."),
                headEnd,
                "failure tick");
        }

        if (!string.Equals(failure.Kind, BundledFailure.FailedClaim, StringComparison.Ordinal)
            && failure.Tick != ticksRun)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The failure bundle's failure tick is {failure.Tick} for a failure of kind "
                    + $"'{failure.Kind}', and it says the run ran {ticksRun} ticks: a failure of that kind "
                    + $"stops the tick it is in, so the run stopped there."),
                headEnd,
                "failure tick");
        }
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
