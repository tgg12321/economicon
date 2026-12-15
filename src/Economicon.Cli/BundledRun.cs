// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;

namespace Economicon.Cli;

/// <summary>
/// The failure bundle one run left: the file it is in, what writing it cost the run, how many times the run
/// re-simulated its world to make it, and the checkpoint the re-simulated world did not match where it did
/// not match one. A run that held leaves none of this, and a reader of <c>report.json</c> sees a bundle with
/// no file and nothing re-simulated.
/// </summary>
/// <param name="File">The bundle's file name in the run folder, or null where the run wrote no bundle.</param>
/// <param name="Milliseconds">What writing it took, measured by the host: a simulation reads no clock.</param>
/// <param name="ReSimulations">How many worlds the run played again to make it: none, or exactly one.</param>
/// <param name="CheckpointsCompared">
/// How many of the run's own checkpoints the world it played again reached and compared on the way.
/// </param>
/// <param name="Difference">The first checkpoint the re-simulated world did not match, where there was one.</param>
internal sealed record BundledRun(
    string? File,
    long Milliseconds,
    int ReSimulations,
    int CheckpointsCompared,
    ReplayDifference? Difference)
{
    /// <summary>What a run that held leaves: no file, no cost and no world played again.</summary>
    public static readonly BundledRun None =
        new(File: null, Milliseconds: 0, ReSimulations: 0, CheckpointsCompared: 0, Difference: null);
}
