// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli.Tests;

/// <summary>
/// A fresh world built from the replay a failure bundle carries, standing at the first tick that replay
/// recorded and having played none of it: what a reader of a bundle restores its snapshot into, and so what
/// a test compares the bundle's snapshot against.
/// </summary>
internal sealed class BundledWorld : IDisposable
{
    private const int TheLatestTickAlone = 1;

    private readonly MemoryStream _written = new();
    private readonly MetricSampler _metrics = new(TheLatestTickAlone);
    private readonly JsonLinesLog _log;
    private readonly JobScheduler _jobs = new(threadCount: 1);

    /// <summary>The world a bundle's replay builds, having played none of that replay.</summary>
    /// <param name="bundle">The bundle whose replay the world is built from.</param>
    /// <param name="catalog">The modules that replay names.</param>
    /// <param name="checkInterval">
    /// How often the world checks its rules, as <see cref="WorldBuilder.CheckInterval"/> counts it: none by
    /// default, so a test comparing state is not stopped by a rule the bundled world already breaks.
    /// </param>
    internal BundledWorld(FailureBundle bundle, ModuleCatalog catalog, int? checkInterval = 0)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(catalog);

        var time = TimeProvider.System;
        _log = new JsonLinesLog(_written, world: 1, LogLevel.Information);
        using var replayFile = new MemoryStream(bundle.Replay.ToArray(), writable: false);
        Run = ReplayedRun.Of(
            Replay.ReadFrom(replayFile, new ReplayReadLimits()),
            catalog.New,
            new ReplayWorldHost
            {
                Time = time,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(time, TheLatestTickAlone, _jobs.ThreadCount),
                Jobs = _jobs,
                CheckInterval = checkInterval,
            });
    }

    internal ReplayedRun Run { get; }

    internal World World => Run.World;

    public void Dispose()
    {
        _jobs.Dispose();
        _metrics.Dispose();
        _log.Dispose();
        _written.Dispose();
    }
}
