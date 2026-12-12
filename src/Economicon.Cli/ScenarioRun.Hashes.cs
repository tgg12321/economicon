// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The hash trail of one run: the hash of the world's state at every checkpoint tick and at the run's last
/// tick, written into <c>report.json</c> and into the run's replay as each of those ticks closes, and folded
/// into one number as it goes. A run never holds the entries it has written (progress.md, T2).
/// </summary>
internal sealed partial class ScenarioRun
{
    /// <summary>
    /// The hash the world's state last had in the run's hash trail, which is the hash of its last tick, or
    /// null where no tick closed. A sweep's report carries it per world, so two worlds can be told apart
    /// without opening either one's report.
    /// </summary>
    public ulong? FinalHash { get; private set; }

    /// <summary>
    /// The run's whole hash trail as one number: the fold of every tick and hash the trail carries, in the
    /// order they were written. Two runs of one seed fold alike exactly when their trails are the same, and
    /// the fold costs one multiply a checkpoint rather than the memory of the trail (TrailFingerprint), so
    /// a sweep can hold every world's trail to the trail of that seed run alone.
    /// </summary>
    public ulong TrailFold { get; private set; } = TrailFingerprint.OffsetBasis;

    // A checkpoint tick is the hash the world has just recorded; the run's last tick, when the interval does
    // not reach it, is taken from the world as it stands, which records nothing and hashes only the stores
    // that were written since their last hash.
    private void RecordTheHash(long tick)
    {
        if (tick % _scenario.Settings.CheckpointInterval == 0)
        {
            FinalHash = _world.FinalStateHash();
            TrailedTheHashOf(tick);
        }
        else if (tick == _scenario.Ticks - 1)
        {
            FinalHash = _world.StateHashNow();
            TrailedTheHashOf(tick);
        }
    }

    // Into the report, into the replay and into the fold, which is the whole trail as one number.
    private void TrailedTheHashOf(long tick)
    {
        var hash = FinalHash!.Value;
        _report.HashTick(tick, hash);
        _played.Checkpoint(tick, hash);
        TrailFold = TrailFingerprint.Folded(TrailFingerprint.Folded(TrailFold, (ulong)tick), hash);
    }
}
