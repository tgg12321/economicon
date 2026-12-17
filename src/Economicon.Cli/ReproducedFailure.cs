// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ replay &lt;bundle&gt; --json</c> prints: whether the bundled failure came back, the failure
/// field for field, how far the playback got and how much of the run's hash trail it compared, and what
/// differed where it did not come back. It names no path, so two hosts that played the same bundle back print
/// the same line.
/// </summary>
/// <param name="Matched">Whether the failure the playback met is the one the bundle records.</param>
/// <param name="RunId">The run that failed, which is the name of the folder it wrote.</param>
/// <param name="Scenario">The scenario that run played.</param>
/// <param name="Kind">
/// What kind of failure the fields below describe: <see cref="BundledFailure.BrokenRule"/>,
/// <see cref="BundledFailure.FailedClaim"/> or <see cref="BundledFailure.EngineError"/>.
/// </param>
/// <param name="Tick">The tick it is at.</param>
/// <param name="Rule">The rule that broke or the claim that failed; empty for an engine error.</param>
/// <param name="Source">What it is about: the store or system of a rule, the system of an engine error.</param>
/// <param name="Module">The module that registered <paramref name="Source"/>.</param>
/// <param name="Message">What the rule, the claim or the error said.</param>
/// <param name="Ticks">How many ticks the playback played.</param>
/// <param name="Checkpoints">How many checkpoints the run recorded.</param>
/// <param name="CheckpointsCompared">How many of them the playback held its own world to.</param>
/// <param name="Differed">
/// What the playback found instead, in one phrase; null where the failure came back.
/// </param>
/// <param name="Milliseconds">What the playback took, measured by the host.</param>
/// <remarks>
/// The failure the fields describe is the one the playback met, or the bundle's own where the playback met
/// none: a reader asking whether a bug is still there is told what happened this time, and told what the
/// report it came from recorded only when nothing happened at all.
/// </remarks>
internal sealed record ReproducedFailure(
    bool Matched,
    string RunId,
    string Scenario,
    string Kind,
    long Tick,
    string Rule,
    string Source,
    string Module,
    string Message,
    long Ticks,
    int Checkpoints,
    int CheckpointsCompared,
    string? Differed,
    long Milliseconds)
{
    /// <summary>The playback of a bundle as it stands once it has met the failure, or failed to.</summary>
    public static ReproducedFailure Of(
        FailureBundle bundle,
        ReplayedRun played,
        BundledFailure reported,
        string? differed,
        long milliseconds)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(played);
        ArgumentNullException.ThrowIfNull(reported);

        return new(
            differed is null,
            bundle.RunId,
            bundle.Scenario,
            reported.Kind,
            reported.Tick,
            reported.Rule,
            reported.Source,
            reported.Module,
            reported.Message,
            played.World.Tick,
            bundle.HashTrail.Count,
            played.CheckpointsCompared,
            differed,
            milliseconds);
    }
}
