// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Economicon.Host;

/// <summary>
/// Where one host frame's wall clock went, and the only thing <see cref="WhyItWasLate"/> reads: a frame's
/// cause is a pure function of these numbers, so the same numbers give the same cause on every machine and
/// the whole table is testable with no clock (work/even-frames/progress.md, the T2 decision record).
/// </summary>
/// <param name="CpuTime">
/// What the whole host frame cost the thread that owns it: pump, views, submission, sound and attribution.
/// </param>
/// <param name="WaitedForAFrameInFlight">
/// How long of that the frame blocked at its start on the oldest frame in flight
/// (<see cref="Render.FrameReport.WaitedForAFrameInFlight"/>).
/// </param>
/// <param name="WaitedForTheWindowsNextImage">
/// How long of that the frame blocked in its submission on the window's next image
/// (<see cref="Render.FrameReport.WaitedForTheWindowsNextImage"/>).
/// </param>
/// <param name="CollectionPause">
/// How long of that the runtime held the managed threads stopped to collect.
/// </param>
/// <param name="ProcessorTime">
/// How much processor time the frame thread was given over the frame, or null where the platform cannot say.
/// Less than the frame's own work means the thread was ready and off a processor for the difference.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct FrameNumbers(
    TimeSpan CpuTime,
    TimeSpan WaitedForAFrameInFlight,
    TimeSpan WaitedForTheWindowsNextImage,
    TimeSpan CollectionPause,
    TimeSpan? ProcessorTime)
{
    /// <summary>
    /// Which one cause took this frame over <paramref name="budget"/>. Asked in the order that leaves the
    /// engine's own work last: each step takes one span out and asks whether the frame would have met the
    /// budget without it, so the engine is blamed only for time nothing outside it accounts for.
    /// </summary>
    // Inlined because a frame inside the budget must cost no more than the one comparison the hitch capture
    // already made: left to the JIT, the call alone put it at 1.80 ns a frame against that comparison's
    // 0.69 ns, and inlined it comes in at 0.44 to 0.50 ns (progress.md, T2).
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public LateFrameCause WhyItWasLate(TimeSpan budget)
    {
        // A frame inside the budget is the whole judgement in one comparison, which is what the hitch
        // capture already paid before any cause was named (work/even-frames/plan.json, T2).
        if (this.CpuTime <= budget)
        {
            return LateFrameCause.NotLate;
        }

        var worked = this.CpuTime - this.WaitedForAFrameInFlight - this.WaitedForTheWindowsNextImage;
        if (worked <= budget)
        {
            return LateFrameCause.WaitingForTheScreen;
        }

        if (worked - this.CollectionPause <= budget)
        {
            return LateFrameCause.ACollectionByTheRuntime;
        }

        if (this.ProcessorTime is not { } given)
        {
            return LateFrameCause.NotExplained;
        }

        // What is left is the frame thread's own time, which it either spent on a processor or spent ready
        // and waiting for one. Work that meets the budget once the time off the processor is out was not the
        // engine's; work that goes over on its own is, however long the thread also waited.
        return given > budget ? LateFrameCause.TheEnginesOwnWork : LateFrameCause.NoProcessorForTheThread;
    }
}
