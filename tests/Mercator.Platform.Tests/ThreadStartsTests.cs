// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using NUnit.Framework;

namespace Mercator.Platform.Tests;

[NonParallelizable]
public unsafe partial class ThreadStartsTests
{
    private static readonly TimeSpan HeldOffTheProcessor = TimeSpan.FromMilliseconds(300);
    private static volatile bool _hasRun;

    [Test]
    [Category("Slow")]
    public void WaitUntilEveryThreadHasBegun_WhileABusyProcessorHoldsOneBack_ReturnsAfterItRan()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.That(() => ThreadStarts.WaitUntilEveryThreadHasBegun(ThreadStarts.LongestWait), Throws.Nothing);
            return;
        }

        Assert.That(HasRunAfterTheWait(), Is.True);
    }

    [SupportedOSPlatform("windows")]
    private static bool HasRunAfterTheWait()
    {
        using var process = Process.GetCurrentProcess();
        var processors = process.ProcessorAffinity;
        var priority = Thread.CurrentThread.Priority;
        var busy = new Thread(() => KeepTheOneProcessorBusy(processors)) { Priority = ThreadPriority.Highest };
        _hasRun = false;
        try
        {
            process.ProcessorAffinity = (nint)(1UL << BitOperations.Log2((ulong)processors));
            Thread.CurrentThread.Priority = ThreadPriority.Highest;
            busy.Start();
            var thread = CreateThread(0, 0, &Run, 0, 0, out _);
            Assert.That(thread, Is.Not.Zero);
            CloseHandle(thread);

            ThreadStarts.WaitUntilEveryThreadHasBegun(ThreadStarts.LongestWait);

            return _hasRun;
        }
        finally
        {
            busy.Join();
            Thread.CurrentThread.Priority = priority;
        }
    }

    [SupportedOSPlatform("windows")]
    private static void KeepTheOneProcessorBusy(nint processorsAfterwards)
    {
        var began = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(began) < HeldOffTheProcessor)
        {
            Thread.SpinWait(64);
        }

        using var process = Process.GetCurrentProcess();
        process.ProcessorAffinity = processorsAfterwards;
    }

    [UnmanagedCallersOnly]
    private static uint Run(nint given)
    {
        _hasRun = true;
        return 0;
    }

    [SupportedOSPlatform("windows")]
    [LibraryImport("kernel32.dll")]
    private static partial nint CreateThread(
        nint security, nuint stack, delegate* unmanaged<nint, uint> start, nint given, uint flags, out uint id);

    [SupportedOSPlatform("windows")]
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
