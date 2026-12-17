// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Persistence;

/// <summary>
/// What a failure bundle a caller reads may not exceed. A bundle comes out of a bug report, which is
/// untrusted input (design section 8), so nothing is held by what its bytes claim: every count is judged
/// against these numbers and against the bytes really there.
/// </summary>
/// <remarks>
/// Only what a bundle could make a reader hold needs a number here. The log lines, the hash trail and the
/// replay are bounded by <see cref="MaxBundleBytes"/> already, since all three are read out of the file's own
/// bytes. The snapshot is the one part that can come to more than the bytes that carry it, because it is
/// compressed, so it has a number of its own.
/// </remarks>
public sealed record FailureBundleReadLimits
{
    /// <summary>
    /// The most bytes a bundle file may hold, counted as they arrive rather than from what the stream says
    /// its length is. 256 MiB: a bundle carries a whole replay (<see cref="ReplayReadLimits.MaxReplayBytes"/>,
    /// 64 MiB) and a compressed snapshot of a world up to <see cref="MaxSnapshotBytes"/> beside it, and this
    /// leaves room for both at their largest.
    /// </summary>
    public int MaxBundleBytes { get; init; } = 256 * 1024 * 1024;

    /// <summary>
    /// The most bytes one chunk may carry, which is also the longest log line a bundle may hold. The writer
    /// copies the replay and the snapshot at 256 KiB a chunk, so
    /// <see cref="ByteLimits.DefaultBlockBytes"/> leaves an order of magnitude over what this build writes.
    /// </summary>
    public int MaxChunkBytes { get; init; } = ByteLimits.DefaultBlockBytes;

    /// <summary>
    /// The most bytes the bundle's snapshot may come to once uncompressed, the same 150 MB the CLI reads an
    /// autosave under: it needs a number of its own because it is the one part of a bundle that can be larger
    /// than the bytes that carry it.
    /// </summary>
    public int MaxSnapshotBytes { get; init; } = 150_000_000;

    /// <summary>
    /// The longest the run's ID, its scenario and the failure's names and message may be. A bundle's head is
    /// written within 64 KiB and a failure's message is the longest of them.
    /// </summary>
    public int MaxTextBytes { get; init; } = 64 * 1024;
}
