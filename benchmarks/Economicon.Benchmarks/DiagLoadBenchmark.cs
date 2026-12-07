// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Cli;
using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Benchmarks;

/// <summary>
/// Times the <c>diag-load</c> scenario tick by tick. The log's lines go to <see cref="Stream.Null"/>, so the
/// times are those of the engine's code and not of a disk: a tick pays for writing each line and for handing
/// every full buffer to the stream. That hand-over (<c>LineBuffer.Flush</c>) calls the stream's <c>Write</c>
/// on the tick's thread, and <c>econ diag</c> gives the log a <see cref="FileStream"/>, so in the verb the
/// tick that fills the buffer pays for the file write too. Measured with that file the budget still held
/// (progress.md of m0-diagnostics, adversary round 1, finding 5).
/// </summary>
public static class DiagLoadBenchmark
{
    // Rings that wrap many times in a run: every tick costs what a tick of a long run costs.
    private const int RingCapacity = 4_096;

    public static DiagLoadCost Run(int warmUpTicks, int measuredTicks)
    {
        var profiler = new Profiler(TimeProvider.System, RingCapacity);
        using var metrics = new MetricSampler(RingCapacity);
        var load = new DiagLoad(profiler, metrics, new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information));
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
