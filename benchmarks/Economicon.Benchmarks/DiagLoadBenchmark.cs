// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Cli;
using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Benchmarks;

/// <summary>
/// Times the <c>diag-load</c> scenario tick by tick. The log's lines go nowhere: a tick pays for writing each
/// line and for handing every full buffer to the host's stream, and what the host then does with the bytes
/// (a file, written by a thread of its own) is not the tick's cost.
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
