// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Economicon.Host;

/// <summary>
/// How much processor time the frame thread was actually given, read once a frame, so a frame the operating
/// system held off a processor is not put down to the engine's own work
/// (work/even-frames/progress.md, the T2 decision record).
/// </summary>
/// <remarks>
/// Windows answers a thread's processor time two ways and neither answers a frame on its own:
/// <c>GetThreadTimes</c> is real time but moves in whole scheduler quanta (measured at 15.625 ms steps on
/// the owner's PC, where a frame is 6.9 ms), and <c>QueryThreadCycleTime</c> resolves a frame but counts CPU
/// cycles, which its own documentation says not to convert to elapsed time. Together they do: the cycles
/// this frame used, over the cycles a quantum of this thread's own running totals has held. A platform with
/// no answer - anything but Windows, a call that fails, or a thread the scheduler has not yet given a whole
/// quantum - answers null, and a late frame is then put down to
/// <see cref="LateFrameCause.NotExplained"/> rather than to a cause the engine cannot stand behind.
/// </remarks>
internal sealed partial class ThreadProcessorTime
{
    // GetCurrentThread answers a pseudo-handle that always means the calling thread, so it is read once and
    // every later read is made on that same thread: the one that owns the host (GameHost.RequireOwner).
    private readonly nint _thread;
    private readonly bool _answers;

    private ulong _cyclesAtTheStart;

    internal ThreadProcessorTime()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        _thread = GetCurrentThread();
        _answers = QueryThreadCycleTime(_thread, out _cyclesAtTheStart);
    }

    /// <summary>
    /// Marks the start of the span to measure. Taken where the frame's own clock starts, so the processor
    /// time answers for exactly the span the frame's wall clock does and not for what the caller did between
    /// two frames.
    /// </summary>
    internal void StartOfTheFrame()
    {
        if (_answers && OperatingSystem.IsWindows())
        {
            QueryThreadCycleTime(_thread, out _cyclesAtTheStart);
        }
    }

    /// <summary>
    /// Processor time the calling thread was given since <see cref="StartOfTheFrame"/>, or null where the
    /// platform cannot say. Platform calls and no bytes on the heap, so a frame may ask every time.
    /// </summary>
    internal TimeSpan? SinceTheStartOfTheFrame()
    {
        if (!_answers || !OperatingSystem.IsWindows())
        {
            return null;
        }

        // A count below the one the frame started at can only mean the start was never read, which would
        // otherwise wrap the unsigned subtraction below into an enormous processor time and read as the
        // engine's own work: exactly the wrong cause to name.
        if (!QueryThreadCycleTime(_thread, out var cycles)
            || !GetThreadTimes(_thread, out _, out _, out var kernel, out var user)
            || cycles < _cyclesAtTheStart)
        {
            return null;
        }

        // Both totals count from the thread's first instruction, so their ratio is the rate this thread
        // burns cycles at while it is running - no vendor constant to guess, and it follows a processor that
        // changes speed. The kernel and user times are in the same 100 ns units as TimeSpan's own ticks.
        var runningTicks = kernel + user;
        if (runningTicks <= 0)
        {
            return null;
        }

        var cyclesATick = cycles / (ulong)runningTicks;
        return cyclesATick == 0
            ? null
            : TimeSpan.FromTicks((long)((cycles - _cyclesAtTheStart) / cyclesATick));
    }

    [SupportedOSPlatform("windows")]
    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint GetCurrentThread();

    [SupportedOSPlatform("windows")]
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryThreadCycleTime(nint thread, out ulong cycles);

    [SupportedOSPlatform("windows")]
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetThreadTimes(
        nint thread, out long creation, out long exit, out long kernel, out long user);
}
