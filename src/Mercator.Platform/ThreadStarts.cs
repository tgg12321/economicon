// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Mercator.Platform;

internal static partial class ThreadStarts
{
    private const uint QueryLimitedInformation = 0x0800;

    private const ulong MoreCyclesThanAStartTakes = 50_000_000;

    internal static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(20);

    internal static void WaitUntilEveryThreadHasBegun(TimeSpan atMost)
    {
        if (OperatingSystem.IsWindows())
        {
            SpinWait.SpinUntil(EveryThreadHasBegun, atMost);
        }
    }

    [SupportedOSPlatform("windows")]
    private static bool EveryThreadHasBegun()
    {
        using var process = Process.GetCurrentProcess();
        return process.Threads.Cast<ProcessThread>().All(HasBegun);
    }

    // Windows runs a new thread's loader work first, so cycles alone do not show that its own code was reached.
    [SupportedOSPlatform("windows")]
    private static bool HasBegun(ProcessThread thread) =>
        thread.ThreadState is System.Diagnostics.ThreadState.Wait or System.Diagnostics.ThreadState.Terminated
        || CyclesOf((uint)thread.Id) is null or > MoreCyclesThanAStartTakes;

    [SupportedOSPlatform("windows")]
    private static ulong? CyclesOf(uint id)
    {
        var thread = OpenThread(QueryLimitedInformation, inheritHandle: false, id);
        if (thread == 0)
        {
            return null;
        }

        ulong? used = QueryThreadCycleTime(thread, out var cycles) ? cycles : null;
        CloseHandle(thread);
        return used;
    }

    [SupportedOSPlatform("windows")]
    [LibraryImport("kernel32.dll")]
    private static partial nint OpenThread(uint access, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint id);

    [SupportedOSPlatform("windows")]
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryThreadCycleTime(nint thread, out ulong cycles);

    [SupportedOSPlatform("windows")]
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
