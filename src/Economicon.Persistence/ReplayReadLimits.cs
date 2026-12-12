// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Persistence;

/// <summary>
/// What a replay a caller reads may not exceed. A replay comes off a disk, out of a bug report or from
/// another player, which is untrusted input (design section 8), so nothing is held by what its bytes claim:
/// every count is judged against these numbers and against the bytes really there. A new set is what a game
/// gets; a host reading a replay from somewhere it trusts even less hands a tighter set to
/// <see cref="Replay.ReadFrom"/>.
/// </summary>
/// <remarks>
/// Only what a replay could make a reader hold needs a number here. The checkpoints and the command log are
/// bounded by <see cref="MaxReplayBytes"/> already: both are read out of the file's own bytes, so neither
/// can come to more than the file was allowed to be. The numbers, and the run length they allow, are in
/// work/m2-replays/progress.md (T4).
/// </remarks>
public sealed record ReplayReadLimits
{
    /// <summary>
    /// The most bytes a replay file may hold, counted as they arrive rather than from what the stream says
    /// its length is. 64 MiB, the bytes one content file of a pack may hold
    /// (<c>Economicon.Content.ContentLimits.MaxFileBytes</c>), which is far past any run this engine records
    /// - a million ticks with a command every other tick and a checkpoint every sixtieth come to some 17 MB -
    /// and small enough that reading one can never exhaust the memory of the smallest PC the engine targets.
    /// </summary>
    public int MaxReplayBytes { get; init; } = 64 * 1024 * 1024;

    /// <summary>
    /// The most modules a replay's head may name. A head is written within the 64 KiB a replay allows it,
    /// which holds 455 modules named at the longest an ID may be, so no replay this engine writes passes
    /// 256; a heavily modded game loads a few hundred.
    /// </summary>
    public int MaxModules { get; init; } = 256;

    /// <summary>
    /// The most bytes one chunk may carry. A command-log chunk is one write of the log's buffer, so at most
    /// <see cref="CommandLogWriter.DefaultBufferByteCapacity"/>, and the largest a writer produces is the
    /// log's own header: <see cref="ByteLimits.DefaultBlockBytes"/> leaves two orders of magnitude over both.
    /// </summary>
    public int MaxChunkBytes { get; init; } = ByteLimits.DefaultBlockBytes;
}
