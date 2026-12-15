// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// What goes into a failure bundle: everything a reader needs to see what the run did and to run it again.
/// The host gathers these from the run's own folder and hands them to <see cref="FailureBundleWriter"/>.
/// </summary>
public sealed record FailureBundleContents
{
    /// <summary>The run's ID, which is the name of the folder it wrote.</summary>
    public required string RunId { get; init; }

    /// <summary>The scenario the run played.</summary>
    public required string Scenario { get; init; }

    /// <summary>The failure the bundle was written for: the first thing the run failed on.</summary>
    public required BundledFailure Failure { get; init; }

    /// <summary>
    /// How often the run checked its world's rules: 0 where it checked none, n where it checked every nth
    /// tick. A replay records none of this, and a playback that checks on other ticks than the run did
    /// breaks a rule on another tick or on none, so it travels with the failure rather than with the replay.
    /// </summary>
    public required int CheckInterval { get; init; }

    /// <summary>
    /// How many ticks the run played. A run stopped by a failing tick counts that tick as unplayed, so this
    /// is the failing tick's own number; a run that played to its end and failed a claim counts them all.
    /// </summary>
    public required long TicksRun { get; init; }

    /// <summary>
    /// The run's replay, read to its end and copied into the bundle as it is read, so a replay of any size
    /// is never held whole in memory. It stays open.
    /// </summary>
    public required Stream Replay { get; init; }

    /// <summary>
    /// The world as it was at the tick before the failure, re-simulated from the run's start; null where the
    /// re-simulation could not reach that tick.
    /// </summary>
    public WorldSnapshot? Snapshot { get; init; }

    /// <summary>The last lines of the run's log, in the order the run wrote them.</summary>
    public IReadOnlyList<string> LogLines { get; init; } = [];

    /// <summary>
    /// How many lines the run's log held in all, of which <see cref="LogLines"/> carries the last: a reader
    /// that sees fewer lines than this knows the log was cut, and by how much.
    /// </summary>
    public long LogLineTotal { get; init; }

    /// <summary>The tick and state hash of every checkpoint the run recorded, in tick order.</summary>
    public IReadOnlyList<ReplayCheckpoint> HashTrail { get; init; } = [];

    /// <summary>
    /// Where re-simulating the run parted from it, when it did: the bundle's snapshot is then of a world the
    /// run never reached, and the bundle says so rather than passing it off as the run's own state.
    /// </summary>
    public ReplayDifference? Difference { get; init; }
}
