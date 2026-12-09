// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace TestMod;

/// <summary>
/// The stand-in mod's benchmark scenario, <c>testmod:workshop</c>: one pass of the workshop's tick, named and
/// budgeted through Economicon.Core's public API alone, as a mod declares its own. Until the mod loader exists
/// (M6) it is handed to <c>econ bench</c> in-process, as the workshop's tick is handed to <c>econ diag</c>.
/// It keeps what the latest pass made, so nothing a pass made outlives it.
/// </summary>
public sealed class WorkshopBenchmark : IDisposable
{
    // The size of one pass: small enough that a fast test runs the whole of it, long enough for a 99th
    // percentile to mean something, and the size the workshop's own allocation test runs (WorkshopTests).
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 1_000;

    // A ring that wraps many times over in a pass, so every tick costs what a tick of a long run costs.
    private const int RingCapacity = 64;

    private const long World = 1;

    // Test data for a stand-in mod, not a budget anyone approved: a tick of one zone, one metric value and
    // one log line costs well under a microsecond on any machine the suite runs on, so these are wide enough
    // never to fail for the machine's sake.
    private static readonly TickBudget Budget = new(
        Median: TimeSpan.FromMicroseconds(100),
        Percentile99: TimeSpan.FromMicroseconds(200),
        Maximum: TimeSpan.FromMilliseconds(1));

    private Profiler? _profiler;
    private MetricSampler? _metrics;
    private JsonLinesLog? _log;

    /// <summary>
    /// The ticks the latest pass ran, warm-up and measured, counted by the one zone each tick opens; none
    /// until it has run. What really ran can then be read after the pass, as the engine's suite allows.
    /// </summary>
    public long TicksRun => _profiler?.ZonesClosed ?? 0;

    /// <summary>The mod's benchmark scenario; nothing runs until <c>econ bench</c> starts it.</summary>
    public BenchmarkScenario Scenario() => new("testmod:workshop", WarmUpTicks, MeasuredTicks, Budget, Start);

    public void Dispose()
    {
        _metrics?.Dispose();
        _log?.Dispose();
    }

    private Action<long> Start(TimeProvider time)
    {
        // The log's lines go to Stream.Null: a tick pays for writing each line and for handing a full buffer
        // over to the log's own thread, and not for a disk.
        var profiler = new Profiler(time, RingCapacity) { Capturing = true };
        var metrics = new MetricSampler(capacity: 1);
        var log = new JsonLinesLog(Stream.Null, World, LogLevel.Information);
        var workshop = new Workshop(profiler, metrics, log);

        // A pass of its own for every start: the runtime holds a sampler's meters until it is disposed, and a
        // log its thread, so a second start disposes the pass before it and the last pass goes on dispose.
        _metrics?.Dispose();
        _log?.Dispose();
        _profiler = profiler;
        _metrics = metrics;
        _log = log;
        return workshop.RunTick;
    }
}
