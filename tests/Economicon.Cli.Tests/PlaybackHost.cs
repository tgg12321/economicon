// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a host hands a playback of a recorded run: a clock, a log, a metric sampler, a profiler and the job
/// scheduler the world's systems split their work with. One of these per playback, because a world claims
/// its metric series from the sampler it is built on and no two worlds share them.
/// </summary>
internal sealed class PlaybackHost : IDisposable
{
    private readonly MemoryStream _written = new();
    private readonly MetricSampler _metrics = new(capacity: 4);
    private readonly JsonLinesLog _log;
    private readonly JobScheduler _jobs = new(threadCount: 1);

    internal PlaybackHost() =>
        _log = new JsonLinesLog(_written, world: 1, LogLevel.Information);

    /// <summary>The services as a playback takes them.</summary>
    internal ReplayWorldHost Services
    {
        get
        {
            var time = TimeProvider.System;
            return new ReplayWorldHost
            {
                Time = time,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(time, capacity: 64),
                Jobs = _jobs,
            };
        }
    }

    public void Dispose()
    {
        _jobs.Dispose();
        _metrics.Dispose();
        _log.Dispose();
        _written.Dispose();
    }
}
