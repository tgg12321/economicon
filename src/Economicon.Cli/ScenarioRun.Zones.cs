// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Cli;

/// <summary>
/// What a run records of itself while it ticks: the ring each thread's profiler zones go into, sized for
/// the trace or the hitch capture it was asked for, and nothing at all for a run asked for neither
/// (design section 9).
/// </summary>
internal sealed partial class ScenarioRun
{
    // What each thread records while a trace is being written: enough for a few hundred ticks of a world of
    // a few dozen systems, and a bound a long run cannot pass. A run of more zones than this keeps its
    // latest ones, which is the profiler's own rule; T5's spike sizes the ring hitch capture needs.
    private const int TraceZonesPerThread = 16_384;

    // What each thread records while hitches are being captured: twice the 1,010 zones of the busiest tick
    // this branch can build, rounded up to a power of two, so a world of one more such system still loses
    // none of the start of its tick, where the cause of a hitch usually is. 64 KiB a thread (progress.md, T5).
    private const int HitchZonesPerThread = 2_048;

    // Nothing is recorded unless a trace or the hitches were asked for: a zone opened while the capture is
    // off costs one check and reads no clock (the diagnostics cost model). The rings are the scheduler's,
    // because a zone opened inside a chunk is recorded under the thread that ran it.
    private static Profiler TheProfilerOf(
        TimeProvider time, JobScheduler jobs, bool writesTrace, bool capturesHitches) =>
        new(time, ZonesPerThread(writesTrace, capturesHitches), jobs.ThreadCount)
        {
            Capturing = writesTrace || capturesHitches,
        };

    // A ring for a trace and a ring for hitches are the same ring: a run asked for both keeps the larger,
    // and a run asked for neither records nothing at all.
    private static int ZonesPerThread(bool writesTrace, bool capturesHitches) =>
        writesTrace ? TraceZonesPerThread : capturesHitches ? HitchZonesPerThread : TheLatestTickAlone;
}
