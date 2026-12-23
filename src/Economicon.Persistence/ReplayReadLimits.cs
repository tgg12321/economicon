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
/// can come to more than the file was allowed to be. A snapshot start is the one part that can come to more
/// than the bytes that carry it, because it is compressed, so it has a number of its own, and the world
/// inputs have one because they are not bytes a reader holds at all but the sizes a playback builds its
/// world at. The numbers, and the run length they allow, are in work/m2-replays/progress.md (T4, T9, T12).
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
    /// The most packs a replay's head may name, which is what a session start claim carries too
    /// (<c>Economicon.Session.SessionStartClaim.MostPacks</c>): one number for how many mods a run may have,
    /// wherever a run says which it had.
    /// </summary>
    public int MaxPacks { get; init; } = 256;

    /// <summary>
    /// The most assemblies a replay's head may name as the code its packs brought, which is what a save
    /// allows too (<see cref="SaveReadLimits.MaxCodeFiles"/>): one number for how much code a run may have
    /// loaded, wherever a run says what it loaded. 1,024 is four assemblies for every pack a replay may
    /// name, and a mod brings one or two.
    /// </summary>
    public int MaxCodeFiles { get; init; } = 1024;

    /// <summary>
    /// The most bytes one chunk may carry, and the most uncompressed bytes one chunk of a snapshot start may
    /// hold. A command-log chunk is one write of the log's buffer, so at most
    /// <see cref="CommandLogWriter.DefaultBufferByteCapacity"/>, and the largest a writer produces is the
    /// log's own header: <see cref="ByteLimits.DefaultBlockBytes"/> leaves two orders of magnitude over both,
    /// and over the 256 KiB a snapshot start is written at.
    /// </summary>
    public int MaxChunkBytes { get; init; } = ByteLimits.DefaultBlockBytes;

    /// <summary>
    /// The most bytes a snapshot start may come to once uncompressed. It needs a number of its own because it
    /// is the one part of a replay that can be larger than the bytes that carry it: a replay within
    /// <see cref="MaxReplayBytes"/> could claim a snapshot of many gigabytes. 150 MB, what the CLI reads an
    /// autosave under, which is four times the largest world this engine has snapshotted.
    /// </summary>
    public int MaxSnapshotBytes { get; init; } = 150_000_000;

    /// <summary>
    /// The largest a number a replay records a world's inputs as may be. These are not bytes a reader holds
    /// but the sizes a playback builds its world at, and a damaged replay must not be able to ask for a
    /// world no machine can make room for: 16,777,216 is, at the four bytes an entity row or a queue slot
    /// costs, 64 MiB of arrays, the same order as the bytes a replay itself may hold, and 167 times the
    /// 100,000 entities of the largest scenario the engine ships (scenarios/core-load.json).
    /// </summary>
    public int MaxWorldInput { get; init; } = 16 * 1024 * 1024;
}
