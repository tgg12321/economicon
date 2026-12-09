// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a host hands a world, made once for a test: the world's seed, a clock that stands still, a log over a
/// stream the test reads back, a metric sampler and a profiler. Tests build their worlds through this, so
/// what every world is given is stated in one place and is disposed with the test.
/// </summary>
internal sealed class WorldHost : IDisposable
{
    /// <summary>The entity-ID bound every world a test builds is given.</summary>
    internal const int MaximumLiveEntityIds = 64;

    private readonly MemoryStream _written = new();
    private readonly int _timedTicks;
    private readonly bool _checksStoreAccess;
    private readonly int _hashInterval;
    private readonly int _hashTicks;

    internal WorldHost(
        ulong seed = 20_261_209, int timedTicks = 8, long clockStep = 0, bool checksStoreAccess = true,
        int hashInterval = 1, int hashTicks = 128)
    {
        Seed = new WorldSeed(seed);
        Time = new FakeTime { Step = clockStep };
        Log = new JsonLinesLog(_written, world: 1, LogLevel.Information);

        // Capturing, so a test reads the zones its world opened: a profiler records none until its host
        // switches a capture on.
        Profiler = new Profiler(Time, capacity: 64) { Capturing = true };
        _timedTicks = timedTicks;
        _checksStoreAccess = checksStoreAccess;
        _hashInterval = hashInterval;
        _hashTicks = hashTicks;
    }

    internal WorldSeed Seed { get; }

    internal FakeTime Time { get; }

    internal JsonLinesLog Log { get; }

    internal MetricSampler Metrics { get; } = new(capacity: 8);

    internal Profiler Profiler { get; }

    /// <summary>A builder of a world with these things, for a test that wants to watch the build itself.</summary>
    internal WorldBuilder Builder(IReadOnlyList<IModule> modules) =>
        new(modules)
        {
            Seed = Seed,
            Time = Time,
            Log = Log,
            Metrics = Metrics,
            Profiler = Profiler,
            MaximumLiveEntityIds = MaximumLiveEntityIds,
            TimedTickCapacity = _timedTicks,
            ChecksStoreAccess = _checksStoreAccess,
            HashInterval = _hashInterval,
            HashTickCapacity = _hashTicks,
        };

    internal World Build(IReadOnlyList<IModule> modules) => Builder(modules).Build();

    /// <summary>The log lines written so far, one JSON string per line.</summary>
    internal string[] Lines()
    {
        Log.Flush();
        return Encoding.UTF8.GetString(_written.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    // The log before the stream it writes: its own thread ends once every line is in the stream.
    public void Dispose()
    {
        Metrics.Dispose();
        Log.Dispose();
        _written.Dispose();
    }
}
