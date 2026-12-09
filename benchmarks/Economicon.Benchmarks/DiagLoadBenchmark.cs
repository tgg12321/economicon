// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Cli;
using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Benchmarks;

/// <summary>
/// Times the <c>diag-load</c> scenario tick by tick. The log's lines go to <see cref="Stream.Null"/>, so the
/// times are those of the engine's code and not of a disk: a tick pays for writing each line and for handing
/// every full buffer over to the log's own thread, which writes it to the stream (progress.md of m1-jobs, T6).
/// </summary>
public static class DiagLoadBenchmark
{
    // Rings that wrap many times in a run: every tick costs what a tick of a long run costs.
    private const int RingCapacity = 4_096;

    // Twice what a tick writes, as the engine suite's diag-load has it: the load runs below its log's limit.
    private const int LogLinesPerTick = 2 * DiagLoad.LinesPerTick;

    public static DiagLoadCost Run(int warmUpTicks, int measuredTicks)
    {
        var profiler = new Profiler(TimeProvider.System, RingCapacity) { Capturing = true };
        using var metrics = new MetricSampler(RingCapacity);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information, LogLinesPerTick);
        var load = new DiagLoad(profiler, metrics, log);
        var tickTimes = new TimeSpan[measuredTicks];
        for (var tick = 0; tick < warmUpTicks; tick++)
        {
            load.RunTick(tick);
        }

        // The warm-up ticks are not timed, so the measured loop below would hold the process's first
        // Stopwatch call - and NativeAOT puts a type's static data on the GC heap when it is first used, which
        // charged 40 B to the tick's thread in 6 of 6 runs of the published binary and none to the JIT's
        // (progress.md, T6). Warm the timing here, where nothing is counted yet.
        _ = Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp());

        var threadBytes = GC.GetAllocatedBytesForCurrentThread();
        var processBytes = GC.GetTotalAllocatedBytes(precise: true);
        for (var tick = 0; tick < measuredTicks; tick++)
        {
            var start = Stopwatch.GetTimestamp();
            load.RunTick(warmUpTicks + tick);
            tickTimes[tick] = Stopwatch.GetElapsedTime(start);
        }

        processBytes = GC.GetTotalAllocatedBytes(precise: true) - processBytes;
        threadBytes = GC.GetAllocatedBytesForCurrentThread() - threadBytes;
        return DiagLoadCost.Of(tickTimes, threadBytes, processBytes);
    }
}
