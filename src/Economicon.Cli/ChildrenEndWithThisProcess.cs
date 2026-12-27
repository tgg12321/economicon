// SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace Economicon.Cli;

/// <summary>
/// Ties every process econ starts to econ's own life on Windows: econ puts itself in a job object whose only
/// handle is its own, so when econ ends for any reason - its own exit, Ctrl+C, the task manager, a crash -
/// Windows ends every process in that job with it. A child measuring a scenario would otherwise keep
/// measuring, and keep the machine busy, after the run that wanted its numbers was gone (goal.md,
/// <c>Done when</c>, item 3).
/// </summary>
/// <remarks>
/// A process started by a process that is in a job is in that job too, and cannot leave it unless the job
/// allows it, so assigning econ itself is what puts every child and every child of a child in it - and
/// nothing econ did not start is ever in it. The same mechanism the repository's own scripts use to tie an
/// agent session's processes to the session (scripts/agent-job.ps1, <c>EnterRun</c>).
/// </remarks>
internal static partial class ChildrenEndWithThisProcess
{
    /// <summary>
    /// Ends every process this one starts from here on when this one ends, and answers whether that holds.
    /// False off Windows, which has no job object: a child there outlives a parent that was stopped, until
    /// its own pass ends. Does nothing after the call that arranged it.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Windows refused to make the job or to put this process in it. Thrown rather than swallowed: a run that
    /// believed its children were tied to it when they were not would leave them behind on the one day it
    /// mattered. An engine error a verb can report, as every other way starting a child can fail is, rather
    /// than a Win32Exception out of the top of econ (<see cref="ChildProcess"/>).
    /// </exception>
    public static bool Arranged()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        lock (TheOneJob)
        {
            _job ??= TheJobOfThisProcess();
            return true;
        }
    }

    // Held for the life of the process and never disposed: closing the last handle is what ends the job, and
    // this process ending is what closes this one. One field because there is one econ in a process.
    private static SafeJobHandle? _job;

    private static readonly Lock TheOneJob = new();

    /// <summary>Windows ends every process in the job when the job's last handle is closed.</summary>
    private const uint KillOnJobClose = 0x2000;

    /// <summary><c>JobObjectExtendedLimitInformation</c>, the class the limits below are set as.</summary>
    private const int ExtendedLimitInformation = 9;

    // A job of its own, with no name, so the handle this call answers is the only one there is and no other
    // process can open it. Made empty and assigned this process afterwards, which is what Windows requires of
    // a process that is already in a job: a nested job has to be an empty one.
    [SupportedOSPlatform("windows")]
    private static SafeJobHandle TheJobOfThisProcess()
    {
        var job = CreateJobObjectW(nint.Zero, null);
        if (job.IsInvalid)
        {
            throw WhatWindowsRefused("make the job its children are to end with", Marshal.GetLastWin32Error());
        }

        var limits = default(JobObjectExtendedLimitInformation);
        limits.BasicLimitInformation.LimitFlags = KillOnJobClose;
        if (!SetInformationJobObject(
                job, ExtendedLimitInformation, ref limits, Marshal.SizeOf<JobObjectExtendedLimitInformation>())
            || !AssignProcessToJobObject(job, GetCurrentProcess()))
        {
            var why = Marshal.GetLastWin32Error();
            job.Dispose();
            throw WhatWindowsRefused("put itself in the job its children are to end with", why);
        }

        return job;
    }

    /// <summary>
    /// What econ could not do and what Windows said about it, as the engine error a verb reports: the one
    /// shape a caller of <see cref="Arranged"/> has to handle, and the shape every other way of failing to
    /// start a child already takes (<see cref="ChildProcess"/>). The Win32 error is kept inside it, because
    /// the code is what a reader of a refusal nobody has seen before would look up.
    /// </summary>
    internal static InvalidOperationException WhatWindowsRefused(string couldNot, int error)
    {
        var windows = new Win32Exception(error);
        return new InvalidOperationException(
            $"econ could not {couldNot}: {windows.Message} Nothing was measured, because a child of a run "
            + "that cannot end its children would go on measuring after the run was stopped.",
            windows);
    }

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeJobHandle CreateJobObjectW(nint attributes, string? name);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetInformationJobObject(
        SafeJobHandle job, int informationClass, ref JobObjectExtendedLimitInformation information, int length);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AssignProcessToJobObject(SafeJobHandle job, nint process);

    [LibraryImport("kernel32.dll")]
    private static partial nint GetCurrentProcess();

    /// <summary>A handle to a job object, closed by the runtime where econ does not hold it for good.</summary>
    private sealed partial class SafeJobHandle() : SafeHandleZeroOrMinusOneIsInvalid(ownsHandle: true)
    {
        protected override bool ReleaseHandle() => CloseHandle(handle);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool CloseHandle(nint handle);
    }

    // The two structures Windows reads the limits out of, laid out as it expects them. Only LimitFlags is
    // set; Windows ignores every other field, each being a limit whose flag this job leaves off.
    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectBasicLimitInformation
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public nuint MinimumWorkingSetSize;
        public nuint MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public nuint Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectExtendedLimitInformation
    {
        public JobObjectBasicLimitInformation BasicLimitInformation;
        public long ReadOperationCount;
        public long WriteOperationCount;
        public long OtherOperationCount;
        public long ReadTransferCount;
        public long WriteTransferCount;
        public long OtherTransferCount;
        public nuint ProcessMemoryLimit;
        public nuint JobMemoryLimit;
        public nuint PeakProcessMemoryUsed;
        public nuint PeakJobMemoryUsed;
    }
}
