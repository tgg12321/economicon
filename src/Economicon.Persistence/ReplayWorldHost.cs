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
    /// Whether the playback's world refuses a system that reads or writes a store it did not declare
    /// (<see cref="Economicon.Sim.WorldBuilder.ChecksStoreAccess"/>). On by default, as it is for any world:
    /// a playback is where a replay's run is looked at, and the check is what says a module misdeclared
    /// itself. A host turns it off to play a replay back at the speed of the run that recorded it, which is
    /// what a benchmark comparing the two has to do.
    /// </summary>
    public bool ChecksStoreAccess { get; init; } = true;
}
