// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The benchmark scenarios the engine itself brings: the suite <c>engine</c>. A game's and a mod's scenarios
/// are declared the same way and handed to <c>econ bench</c> beside these. The suite keeps what the latest
/// pass of a scenario made, so what really ran can be read after the pass and nothing a pass made outlives it.
/// Public so the tests can run the suite, as <see cref="DiagLoad"/> is.
/// </summary>
public sealed class EngineSuite : IDisposable
{
    /// <summary>The suite's name: the pack part of every scenario name below.</summary>
    public const string Name = "engine";

    // diag-load's M0 definition: 10,000 measured ticks after 100 warm-up ticks, each one a thousand profiler
    // zones, a thousand metric values across a hundred series and a hundred log lines
    // (work/m0-diagnostics/goal.md; work/m1-measurement/questions.md, A9 on why the warm-up stays at 100).
    private const int DiagLoadWarmUpTicks = 100;
    private const int DiagLoadMeasuredTicks = 10_000;

    // The owner's approved M0 budget for diag-load (work/m1-measurement/goal.md, *Performance*).
    private static readonly TickBudget DiagLoadBudget = new(
        Median: TimeSpan.FromMicroseconds(200),
        Percentile99: TimeSpan.FromMicroseconds(400),
        Maximum: TimeSpan.FromMilliseconds(2));

    // Rings that wrap many times over in a pass, as the old benchmark program's do, so every tick costs what
    // a tick of a long run costs (benchmarks/Economicon.Benchmarks/DiagLoadBenchmark.cs).
    private const int RingCapacity = 4_096;

    // fixed-math's definition: a million overflow-checked Fixed64 multiply-and-adds a tick
    // (work/m1-fixed-math/goal.md, *Performance*). An odd count of measured ticks puts the median on the
    // middle tick rather than the lower of two, and 101 is the first odd count whose 99th percentile is not
    // the slowest tick, by the nearest rank the measurement takes percentiles at
    // (ScenarioMeasurement.AtPercent). A tick is milliseconds rather than microseconds, so a longer run would
    // buy a steadier median with seconds of every pass. Five warm-up ticks: the engine compiles a method once
    // and for all on its first call (TieredCompilation is off), so there is no tier to climb out of, only
    // caches to fill.
    private const int FixedMathWarmUpTicks = 5;
    private const int FixedMathMeasuredTicks = 101;

    // The goal's provisional budget was a median of 6.9 ms, the whole frame at 144 fps. Four Release runs on
    // the owner's PC measured medians of 1.322 to 1.341 ms and 99th percentiles to 1.385 ms, and a loaded
    // machine took a 99th percentile to 2.607 ms (work/m1-fixed-math/progress.md, T6), so the median is
    // tightened to 1.9x the slowest median measured and the 99th percentile to 2.5x the worst, which leaves
    // room for the owner's own game beside the run. The slowest tick keeps the frame: a million products may
    // not cost a whole frame, however loaded the machine. A provisional budget may be tightened and never
    // loosened (goal.md, *Performance*).
    private static readonly TickBudget FixedMathBudget = new(
        Median: TimeSpan.FromMilliseconds(2.5),
        Percentile99: TimeSpan.FromMilliseconds(3.5),
        Maximum: TimeSpan.FromMilliseconds(6.9));

    private const long World = 1;

    private Profiler? _diagLoadProfiler;
    private MetricSampler? _diagLoadMetrics;
    private FixedMathLoad? _fixedMath;

    /// <summary>
    /// The ticks the latest pass of <c>diag-load</c> ran, warm-up and measured, counted by the thousand
    /// profiler zones each tick opens; none until it has run.
    /// </summary>
    public long DiagLoadTicksRun => (_diagLoadProfiler?.ZonesClosed ?? 0) / DiagLoad.ZonesPerTick;

    /// <summary>
    /// The sum of every product the latest pass of <c>fixed-math</c> accumulated; zero until it has run. A
    /// tick's million products are the pass's whole work, so the sum says which ticks really ran: nothing in
    /// the loop can be dropped while its sum is read here.
    /// </summary>
    public Fixed64 FixedMathAccumulated => _fixedMath?.Accumulated ?? Fixed64.Zero;

    /// <summary>The suite's scenarios, in the order one pass of the suite runs them (questions.md, A8).</summary>
    public BenchmarkScenario[] Scenarios() =>
    [
        new($"{Name}:diag-load", DiagLoadWarmUpTicks, DiagLoadMeasuredTicks, DiagLoadBudget, StartDiagLoad),
        new($"{Name}:fixed-math", FixedMathWarmUpTicks, FixedMathMeasuredTicks, FixedMathBudget, StartFixedMath),
    ];

    public void Dispose() => _diagLoadMetrics?.Dispose();

    private Action<long> StartDiagLoad(TimeProvider time)
    {
        // The log's lines go to Stream.Null, as the old benchmark program's do: a tick pays for writing each
        // line and for handing a full buffer to the stream, and not for a disk (DiagLoadBenchmark).
        var profiler = new Profiler(time, RingCapacity);
        var metrics = new MetricSampler(RingCapacity);
        var load = new DiagLoad(profiler, metrics, new JsonLinesLog(Stream.Null, World, LogLevel.Information));

        // A pass of its own for every start. Nothing starts a suite twice today — the verb makes a new one
        // for each run — but the runtime holds a sampler's meters until it is disposed, so a second start
        // disposes the pass before it and the last pass goes on dispose.
        _diagLoadMetrics?.Dispose();
        _diagLoadProfiler = profiler;
        _diagLoadMetrics = metrics;
        return load.RunTick;
    }

    // A pass of its own for every start, as diag-load has: the sum read after a pass is that pass's alone.
    // The loop reads no clock, so the host's is not passed on.
    private Action<long> StartFixedMath(TimeProvider time)
    {
        var load = new FixedMathLoad();
        _fixedMath = load;

        return load.RunTick;
    }
}
