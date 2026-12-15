// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Persistence;

/// <summary>
/// Writes a failure bundle, the one file a failed run leaves for whoever looks into it (design section 9):
/// the run's replay, the world as it was the tick before the failure, the last of its log and its hash trail,
/// written as <see cref="FailureBundleFormat"/> lays them out.
/// </summary>
/// <remarks>
/// The replay is copied from the run's own file as it is read and the snapshot writes itself the way a save
/// does, both into chunks of this file: a bundle of a large world holds one chunk in memory at a time, not
/// the file.
/// </remarks>
public static class FailureBundleWriter
{
    /// <summary>The version of the layout this build writes.</summary>
    public const int Format = FailureBundleFormat.Version;

    /// <summary>
    /// Writes <paramref name="contents"/> to <paramref name="output"/> as a failure bundle.
    /// </summary>
    /// <param name="output">Where the bundle is written; it stays open.</param>
    /// <param name="contents">What the bundle holds.</param>
    /// <exception cref="ByteFormatException">
    /// The run's names, the failure's message or a log line take more bytes than a bundle holds for them.
    /// </exception>
    public static void Write(Stream output, FailureBundleContents contents)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(contents);

        WriteTheHead(output, contents);
        CopyTheReplay(output, contents.Replay);
        WriteTheSnapshot(output, contents.Snapshot);
        WriteTheLog(output, contents.LogLines);
        WriteTheHashTrail(output, contents.HashTrail);
        WriteTheDifference(output, contents.Difference);
        output.Flush();
    }

    private static void WriteTheHead(Stream output, FailureBundleContents contents)
    {
        var head = new ByteWriter(FailureBundleFormat.HeadByteLimit);
        head.WriteRawBytes(FailureBundleFormat.Magic);
        head.WriteByte(FailureBundleFormat.Version);
        head.WriteUInt32(EngineInfo.SimulationVersion);
        head.WriteText(contents.RunId);
        head.WriteText(contents.Scenario);
        head.WriteText(contents.Failure.Kind);
        head.WriteInt64(contents.Failure.Tick);
        head.WriteText(contents.Failure.Rule);
        head.WriteText(contents.Failure.Source);
        head.WriteText(contents.Failure.Module);
        head.WriteText(contents.Failure.Message);
        head.WriteInt64(contents.LogLineTotal);
        head.WriteInt32(contents.CheckInterval);
        head.WriteInt64(contents.TicksRun);
        output.Write(head.Written);
    }

    private static void CopyTheReplay(Stream output, Stream replay)
    {
        using var chunks = new FileChunks(output, FailureBundleFormat.ReplayChunk, copy: null);
        replay.CopyTo(chunks, FailureBundleFormat.ChunkSizeBytes);
    }

    private static void WriteTheSnapshot(Stream output, WorldSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            return;
        }

        using var chunks = new FileChunks(output, FailureBundleFormat.SnapshotChunk, copy: null);
        snapshot.WriteTo(chunks, FailureBundleFormat.ChunkSizeBytes);
    }

    // A line a chunk, so a reader gives back the lines the run wrote rather than a block it has to split
    // again. The writer's limit is the most one chunk may carry, which is what a reader accepts as well.
    private static void WriteTheLog(Stream output, IReadOnlyList<string> lines)
    {
        if (lines.Count == 0)
        {
            return;
        }

        var line = new ByteWriter(ByteLimits.DefaultBlockBytes);
        using var chunks = new FileChunks(output, FailureBundleFormat.LogLineChunk, copy: null);
        foreach (var text in lines)
        {
            line.Clear();
            line.WriteText(text);
            chunks.Write(line.Written);
        }
    }

    private static void WriteTheHashTrail(Stream output, IReadOnlyList<ReplayCheckpoint> trail)
    {
        if (trail.Count == 0)
        {
            return;
        }

        var checkpoint = new ByteWriter(
            FailureBundleFormat.CheckpointBytes, FailureBundleFormat.CheckpointBytes);
        using var chunks = new FileChunks(output, FailureBundleFormat.CheckpointChunk, copy: null);
        foreach (var at in trail)
        {
            checkpoint.Clear();
            checkpoint.WriteInt64(at.Tick);
            checkpoint.WriteUInt64(at.Hash);
            chunks.Write(checkpoint.Written);
        }
    }

    private static void WriteTheDifference(Stream output, ReplayDifference? difference)
    {
        if (difference is null)
        {
            return;
        }

        var bytes = new ByteWriter(
            FailureBundleFormat.DifferenceBytes, FailureBundleFormat.DifferenceBytes);
        bytes.WriteInt64(difference.Value.Tick);
        bytes.WriteUInt64(difference.Value.Recorded);
        bytes.WriteUInt64(difference.Value.Played);
        using var chunks = new FileChunks(output, FailureBundleFormat.DifferenceChunk, copy: null);
        chunks.Write(bytes.Written);
    }
}
