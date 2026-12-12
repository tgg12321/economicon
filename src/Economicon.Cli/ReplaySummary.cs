// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ replay --json</c> prints: which engine behaviour and which modules recorded the replay, what
/// its world was built from and the tick it begins at, how many of its checkpoints were compared, the first
/// one whose hash differs with both hashes, the orders the playback's world refused, and what the playback
/// took. It names no path, so two hosts that played the same replay back print the same line.
/// </summary>
internal sealed record ReplaySummary(
    bool Pass,
    int FormatVersion,
    int SimulationVersion,
    IReadOnlyList<ReplayedModule> Modules,
    ulong Seed,
    long? StartsAtTick,
    long Ticks,
    int Checkpoints,
    int CheckpointsCompared,
    long? FirstDifferingTick,
    string? RecordedHash,
    string? PlayedHash,
    string FinalHash,
    int Rejected,
    int RejectedLimit,
    IReadOnlyList<ReplayRejection> RejectedCommands,
    long Milliseconds)
{
    /// <summary>The playback as it stands once it has run to its end or stopped at a difference.</summary>
    public static ReplaySummary Of(Replay replay, ReplayedRun played, bool pass, long milliseconds)
    {
        ArgumentNullException.ThrowIfNull(replay);
        ArgumentNullException.ThrowIfNull(played);

        var modules = new ReplayedModule[replay.Modules.Count];
        for (var order = 0; order < modules.Length; order++)
        {
            modules[order] = new ReplayedModule(
                replay.Modules[order].Id.ToString(), replay.Modules[order].Version.ToString());
        }

        var refused = played.Rejections;
        var rejected = new ReplayRejection[refused.Length];
        for (var order = 0; order < rejected.Length; order++)
        {
            rejected[order] = new ReplayRejection(
                refused[order].Tick,
                refused[order].PlayerSlot,
                refused[order].Sequence,
                refused[order].Type.ToString(),
                refused[order].Reason.ToString());
        }

        var difference = played.FirstDifference;
        return new(
            pass,
            replay.Version,
            replay.SimulationVersion,
            modules,
            replay.WorldInputs.Seed.Value,
            replay.Snapshot?.Tick,
            played.Ticks,
            replay.Checkpoints.Count,
            played.CheckpointsCompared,
            difference?.Tick,
            difference is { } first ? TrailRow.Hex(first.Recorded) : null,
            difference is { } differed ? TrailRow.Hex(differed.Played) : null,
            TrailRow.Hex(played.LastPlayedHash),
            played.Rejected,
            ReplayedRun.RejectionsKept,
            rejected,
            milliseconds);
    }
}
