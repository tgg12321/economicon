# SPDX-License-Identifier: AGPL-3.0-only
#
# Keeps agent work off the cores and the cache a game is using on this PC.
#
# The owner plays games on the machine agents work on. Lowering priority is not enough: a measurement on the
# owner's Ryzen 9 9950X3D (2026-12-06) showed a cache-hungry thread slowing about 7x when lowest-priority work
# ran on other cores of the same CCD, and about 1 % when that work ran only on the other CCD. The harm is the
# shared L3 cache and shared cores, which priority does not touch.
#
# So agent sessions run inside a Windows job object that every process they start joins (builds, test hosts,
# compiler servers), with two limits the processes cannot undo:
#   - affinity to the processors that do not share the largest L3 cache (the 3D V-Cache CCD games run on);
#   - the BelowNormal priority class.
# On a machine whose L3 caches are all the same size, only the priority limit applies.
# Sources: https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects (children join by default),
# https://learn.microsoft.com/en-us/windows/win32/api/winnt/ns-winnt-jobobject_basic_limit_information.
#
#   . scripts/agent-job.ps1; Enter-AgentJob            # put this process (and what it starts) in the job
#   Enter-RunJob                                       # end everything this process starts when it ends itself
#   Stop-RunLeftovers                                  # end what is still running of it now
#   pwsh scripts/agent-job.ps1 -Show                   # print the processors agents get, and the job's members

[CmdletBinding()]
param([switch]$Show)

if (-not ('Economicon.AgentJob' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Economicon
{
    public static class AgentJob
    {
        // One job per user session, shared by every autopilot run, so limits are set in one place.
        public const string Name = "Economicon.Agents";

        const int JobObjectBasicLimitInformation = 2;
        const int JobObjectBasicProcessIdList = 3;
        const uint LimitAffinity = 0x10;
        const uint LimitPriorityClass = 0x20;
        const uint BelowNormalPriorityClass = 0x4000;
        const int RelationCache = 2;
        const int CacheLevel3 = 3;
        const uint ProcessSetQuotaAndTerminate = 0x0100 | 0x0001;
        const uint JobAllAccess = 0x1F001F;

        [StructLayout(LayoutKind.Sequential)]
        struct BasicLimitInformation
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr CreateJobObjectW(IntPtr attributes, string name);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr OpenJobObjectW(uint access, bool inherit, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref BasicLimitInformation info, int length);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool QueryInformationJobObject(IntPtr job, int infoClass, IntPtr info, int length, IntPtr returned);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool IsProcessInJob(IntPtr process, IntPtr job, out bool result);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(uint access, bool inherit, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetLogicalProcessorInformationEx(int relationship, IntPtr buffer, ref uint length);

        /// The processors that do not share the largest L3 cache; 0 when every L3 is the same size.
        public static ulong ProcessorsAwayFromLargestCache()
        {
            var caches = new List<KeyValuePair<uint, ulong>>();
            uint length = 0;
            GetLogicalProcessorInformationEx(RelationCache, IntPtr.Zero, ref length);
            IntPtr buffer = Marshal.AllocHGlobal((int)length);
            try
            {
                if (!GetLogicalProcessorInformationEx(RelationCache, buffer, ref length))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                for (int offset = 0; offset < length;)
                {
                    IntPtr record = buffer + offset;
                    int size = Marshal.ReadInt32(record, 4);
                    // CACHE_RELATIONSHIP after the 8-byte header: Level at 8, CacheSize at 12, GroupMask.Mask at 40.
                    if (Marshal.ReadByte(record, 8) == CacheLevel3)
                        caches.Add(new KeyValuePair<uint, ulong>((uint)Marshal.ReadInt32(record, 12), (ulong)Marshal.ReadInt64(record, 40)));
                    offset += size;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
            uint largest = 0, smallest = uint.MaxValue;
            foreach (var cache in caches)
            {
                largest = Math.Max(largest, cache.Key);
                smallest = Math.Min(smallest, cache.Key);
            }
            if (caches.Count < 2 || largest == smallest) return 0;
            ulong mask = 0;
            foreach (var cache in caches)
                if (cache.Key < largest) mask |= cache.Value;
            return mask;
        }

        /// Opens the shared job, creating it with its limits the first time.
        static IntPtr OpenOrCreate(ulong affinity)
        {
            IntPtr job = OpenJobObjectW(JobAllAccess, false, Name);
            if (job != IntPtr.Zero) return job;
            job = CreateJobObjectW(IntPtr.Zero, Name);
            if (job == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
            var limits = new BasicLimitInformation
            {
                LimitFlags = LimitPriorityClass | (affinity != 0 ? LimitAffinity : 0),
                PriorityClass = BelowNormalPriorityClass,
                Affinity = new UIntPtr(affinity),
            };
            if (!SetInformationJobObject(job, JobObjectBasicLimitInformation, ref limits, Marshal.SizeOf(limits)))
            {
                int error = Marshal.GetLastWin32Error();
                CloseHandle(job);
                throw new Win32Exception(error);
            }
            return job;
        }

        static IntPtr held;

        /// Puts a running process in the job; processes it starts from then on join too.
        public static void Enter(int processId, ulong affinity)
        {
            IntPtr job = OpenOrCreate(affinity);
            IntPtr process = OpenProcess(ProcessSetQuotaAndTerminate, false, processId);
            if (process == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                bool inJob;
                if (IsProcessInJob(process, job, out inJob) && inJob) return;
                if (!AssignProcessToJobObject(job, process)) throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            finally
            {
                CloseHandle(process);
                // Kept open for this process's life: a job's name is dropped when its last handle closes, even
                // while processes are still in it, and the name is how other runs and -Show find it.
                held = job;
            }
        }

        const int JobObjectExtendedLimitInformation = 9;
        const uint LimitKillOnJobClose = 0x2000;

        [StructLayout(LayoutKind.Sequential)]
        struct ExtendedLimitInformation
        {
            public BasicLimitInformation Basic;
            public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes;
            public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemory, PeakJobMemory;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref ExtendedLimitInformation info, int length);

        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();

        static IntPtr run;

        /// Puts this process in a job of its own that Windows ends, with everything in it, when this process
        /// ends for any reason: the only handle to it is this process's, and no child inherits it.
        public static void EnterRun()
        {
            if (run != IntPtr.Zero) return;
            IntPtr job = CreateJobObjectW(IntPtr.Zero, null);
            if (job == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
            var limits = new ExtendedLimitInformation();
            limits.Basic.LimitFlags = LimitKillOnJobClose;
            if (!SetInformationJobObject(job, JobObjectExtendedLimitInformation, ref limits, Marshal.SizeOf(limits))
                || !AssignProcessToJobObject(job, GetCurrentProcess()))
            {
                int error = Marshal.GetLastWin32Error();
                CloseHandle(job);
                throw new Win32Exception(error);
            }
            run = job;
        }

        /// The ids of the processes in this process's own job, itself included; none before EnterRun.
        public static int[] RunMembers()
        {
            return run == IntPtr.Zero ? new int[0] : MembersOf(run);
        }

        /// The ids of the processes in the shared job, or none when it does not exist.
        public static int[] Members()
        {
            IntPtr job = OpenJobObjectW(JobAllAccess, false, Name);
            if (job == IntPtr.Zero) return new int[0];
            try { return MembersOf(job); }
            finally { CloseHandle(job); }
        }

        static int[] MembersOf(IntPtr job)
        {
            const int capacity = 4096;
            int bytes = 8 + capacity * IntPtr.Size;
            IntPtr buffer = Marshal.AllocHGlobal(bytes);
            try
            {
                if (!QueryInformationJobObject(job, JobObjectBasicProcessIdList, buffer, bytes, IntPtr.Zero))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                int count = Marshal.ReadInt32(buffer, 4);
                var ids = new int[count];
                for (int i = 0; i < count; i++) ids[i] = (int)Marshal.ReadIntPtr(buffer, 8 + i * IntPtr.Size);
                return ids;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }
}
'@
}

function Enter-AgentJob([int]$ProcessId = $PID) {
    if (-not $IsWindows) { return }
    [Economicon.AgentJob]::Enter($ProcessId, [Economicon.AgentJob]::ProcessorsAwayFromLargestCache())
    # A compiler server or MSBuild node started outside the job would be reused by builds inside it and run
    # unconfined, so agent builds start their own and keep none: seconds per build, not minutes.
    $env:MSBUILDDISABLENODEREUSE = '1'
    $env:UseSharedCompilation = 'false'
    # A NativeAOT publish on Windows finds the C++ linker through vcvarsall.bat, which calls vswhere.exe by
    # name; the Visual Studio installer does not put its folder on PATH, so the publish fails without this.
    $installer = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer'
    if ((Test-Path (Join-Path $installer 'vswhere.exe')) -and -not (($env:Path -split ';') -contains $installer)) {
        $env:Path = $env:Path.TrimEnd(';') + ';' + $installer
    }
}

# Everything this process starts from here on ends with it, however it ends: a test host, a build helper or a
# program a session left behind cannot stay on the PC. Call it after Enter-AgentJob, whose job this one sits in.
function Enter-RunJob {
    if ($IsWindows) { [Economicon.AgentJob]::EnterRun() }
}

# Ends what this process started and has not finished, after giving it a moment to finish by itself (git tidies its
# store in the background). For a point where nothing should be running. Gives the names of what it ended.
function Stop-RunLeftovers([int]$GraceSeconds = 30) {
    if (-not $IsWindows) { return }
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    while (@([Economicon.AgentJob]::RunMembers() | Where-Object { $_ -ne $PID }) -and $clock.Elapsed.TotalSeconds -lt $GraceSeconds) {
        Start-Sleep -Milliseconds 500
    }
    # Twice: a process may start another while it is being ended.
    foreach ($pass in 1..2) {
        foreach ($id in [Economicon.AgentJob]::RunMembers()) {
            if ($id -eq $PID) { continue }
            $left = Get-Process -Id $id -ErrorAction SilentlyContinue
            if ($left) { $left.ProcessName; Stop-Process -Id $id -Force -ErrorAction SilentlyContinue }
        }
    }
}

if ($Show) {
    $mask = [Economicon.AgentJob]::ProcessorsAwayFromLargestCache()
    $cpus = @(0..63 | Where-Object { $mask -band ([uint64]1 -shl $_) })
    if ($cpus) { "agents get processors $($cpus[0])-$($cpus[-1]) (mask 0x{0:X})" -f $mask } else { 'agents get every processor (all L3 caches are the same size); priority limit only' }
    $members = [Economicon.AgentJob]::Members()
    "processes in the job: $($members.Count)"
    $members | ForEach-Object { Get-Process -Id $_ -ErrorAction SilentlyContinue } |
        ForEach-Object { '  {0}({1}) priority {2} affinity 0x{3:X}' -f $_.ProcessName, $_.Id, $_.PriorityClass, ($_.ProcessorAffinity.ToInt64() -band 0xFFFFFFFFL) }
}
