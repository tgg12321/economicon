// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Reports.Tests;

/// <summary>
/// What a world needs around it for the tests that run one: a log that goes nowhere and one worker thread.
/// Several worlds are built from one of these - a recorded run and its replay, or a world whose tick throws
/// - so each is given exactly the same things; each gets a metric sampler of its own, because a sampler
/// holds the series its world declares and no two worlds may declare the same series into one.
/// </summary>
internal sealed class AWorldToRun : IDisposable
{
    /// <summary>The most payload bytes a command of these worlds carries.</summary>
    internal const int CommandPayloadByteLimit = 64;

    private readonly MemoryStream _logged = new();
    private readonly JobScheduler _jobs = new(threadCount: 1);
    private readonly JsonLinesLog _log;
    private readonly List<MetricSampler> _samplers = [];

    internal AWorldToRun() => _log = new JsonLinesLog(_logged, world: 1, LogLevel.Information);

    /// <summary>
    /// A world built from <paramref name="modules"/>, or from the till alone where a test names none.
    /// </summary>
    internal World Build(params IModule[] modules)
    {
        var metrics = new MetricSampler(capacity: 8);
        _samplers.Add(metrics);
        return new WorldBuilder(modules.Length > 0 ? modules : [new TillModule()])
        {
            Seed = new WorldSeed(20_261_224),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 8),
            Jobs = _jobs,
            ChunkSize = 16,
            MaximumLiveEntityIds = 8,
            TimedTickCapacity = 8,
            CommandCapacity = 8,
            CommandPayloadByteCapacity = 256,
            CommandPayloadByteLimit = CommandPayloadByteLimit,
        }.Build();
    }

    public void Dispose()
    {
        _jobs.Dispose();
        foreach (var sampler in _samplers)
        {
            sampler.Dispose();
        }

        _log.Dispose();
        _logged.Dispose();
    }
}
