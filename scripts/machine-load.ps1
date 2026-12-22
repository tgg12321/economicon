# SPDX-License-Identifier: AGPL-3.0-only
#
# Measures how much of this PC other programs use while a piece of our own work runs, for check.ps1.
#
#   . scripts/machine-load.ps1
#   $start = Start-LoadMeasure          # null where it cannot be measured (not Windows, or no job object)
#   ...work...
#   $share = Get-OtherProgramsLoad $start   # 0.0 to 1.0 of all processors, averaged since the start; or null
#
# Everything busy on the machine, less what this process and everything it started used. Our share comes from a
# job object, which still counts processes that have exited (test hosts do); adding up live processes would
# miss them and call our own work somebody else's.
# Source: https://learn.microsoft.com/en-us/windows/win32/api/winnt/ns-winnt-jobobject_basic_accounting_information

function Initialize-MachineLoad {
    if ('Economicon.MachineLoad' -as [type]) { return }
    Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Economicon
{
    public static class MachineLoad
    {
        const int JobObjectBasicAccountingInformation = 1;

        [StructLayout(LayoutKind.Sequential)]
        struct BasicAccounting
        {
            public long TotalUserTime;
            public long TotalKernelTime;
            public long ThisPeriodTotalUserTime;
            public long ThisPeriodTotalKernelTime;
            public uint TotalPageFaultCount;
            public uint TotalProcesses;
            public uint ActiveProcesses;
            public uint TotalTerminatedProcesses;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr CreateJobObjectW(IntPtr attributes, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool QueryInformationJobObject(IntPtr job, int infoClass, out BasicAccounting info, int length, IntPtr returned);

        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        // Held for this process's life. The job sets no limits; it nests inside the agents' job.
        static IntPtr job;

        static void EnterJob()
        {
            if (job != IntPtr.Zero) return;
            IntPtr created = CreateJobObjectW(IntPtr.Zero, null);
            if (created == IntPtr.Zero || !AssignProcessToJobObject(created, GetCurrentProcess()))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            job = created;
        }

        /// Processor time so far, in 100 ns units: { all there was, what was used, what we used }.
        public static long[] Read()
        {
            EnterJob();
            BasicAccounting ours;
            if (!QueryInformationJobObject(job, JobObjectBasicAccountingInformation, out ours, Marshal.SizeOf(typeof(BasicAccounting)), IntPtr.Zero))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            long idle, kernel, user;
            if (!GetSystemTimes(out idle, out kernel, out user)) throw new Win32Exception(Marshal.GetLastWin32Error());
            // Kernel time includes idle time.
            return new[] { kernel + user, kernel + user - idle, ours.TotalUserTime + ours.TotalKernelTime };
        }
    }
}
'@
}

function Start-LoadMeasure {
    if (-not $IsWindows) { return $null }
    try {
        Initialize-MachineLoad
        , [Economicon.MachineLoad]::Read()
    }
    catch { $null }
}

function Get-OtherProgramsLoad([long[]]$Start) {
    if (-not $Start) { return $null }
    try { $end = [Economicon.MachineLoad]::Read() } catch { return $null }
    $all = $end[0] - $Start[0]
    if ($all -le 0) { return $null }
    [Math]::Max(0.0, (($end[1] - $Start[1]) - ($end[2] - $Start[2])) / $all)
}
