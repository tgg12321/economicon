// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Persistence;

/// <summary>
/// What a host lends the world a replay is played back in: the clock its systems time their work by, the log,
/// metric sampler and profiler they write into, and the thread pool they split their work across.
/// </summary>
/// <remarks>
/// A replay records none of these, because none of them changes what a run computes (see
/// <see cref="ReplayWorldInputs"/>), so the host playing one back brings its own. That is why a playback on
/// another thread count than the recording still reaches the same checkpoint hashes.
/// </remarks>
public sealed record ReplayWorldHost
{
    /// <summary>The clock the world times its ticks by. Nothing a run computes reads it.</summary>
    public required TimeProvider Time { get; init; }

    /// <summary>Where the world's systems write their log lines, metrics and tick timings.</summary>
    public required JsonLinesLog Log { get; init; }

    public required MetricSampler Metrics { get; init; }

    public required Profiler Profiler { get; init; }

    /// <summary>The thread pool the world's systems run their chunks on. Stays the host's to dispose.</summary>
    public required JobScheduler Jobs { get; init; }

    /// <summary>
    /// Whether the played-back world checks its invariants, which it does unless a host says otherwise. A
    /// host that plays a run back to photograph the world it left - what a failure bundle carries - turns
    /// them off: the checks the run made are what the run reported, and a world checking its rules oftener
    /// than the run did would stop at a tick the run got past. A check reads state and never changes it, so
    /// a playback reaches the same checkpoint hashes either way.
    /// </summary>
    public bool ChecksRules { get; init; } = true;
}
