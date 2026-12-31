// SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Mercator.Quality.Tests;

/// <summary>
/// Ends the programs this process started when this process itself ends, however it ends. A test stops its own
/// programs, but a test host that is killed (a gate stopped half way, a session closed) runs no code of its
/// own, and a program it had started then ran on with nobody left to stop it: one spun for 2.7 hours.
/// </summary>
internal static partial class ProgramsLeftRunning
{
    private const int ExtendedLimitInformation = 9;
    private const uint KillOnJobClose = 0x2000;

    // It leads a group of its own, so what ends this process does not end it first, and it learns that this
    // process has gone from the end of its input, which the operating system closes for a killed process too.
    // A group is dropped once its program has finished and left nothing in it: its number may then be given
    // to somebody else's.
    private const string EndTheGroupsNamedWhenTheInputEnds =
        """
        use Time::HiRes 'time';
        open(my $log, '>', "/tmp/watch-$$.log"); $log->autoflush(1); my $host = getppid();
        printf $log "%.4f up for %d\n", time, $host;
        setpgrp(0, 0);
        my %running;
        while (my $line = <STDIN>) {
            my ($what, $id) = split ' ', $line;
            printf $log "%.4f told %s %s\n", time, $what, $id;
            $running{$id} = 1 if $what eq 'started';
            delete $running{$id} if $what eq 'finished' && !kill(0, -$id);
        }
        printf $log "%.4f input ended\n", time;
        for (keys %running) { my $n = kill 'KILL', $_, -$_; printf $log "%.4f killed %s: %d %s\n", time, $_, $n, $!; }
        """;

    /// <summary>
    /// The perl that ends the programs on Unix; none on Windows, where everything this process starts is in
    /// its job instead.
    /// </summary>
    private static readonly Process? Watcher = OperatingSystem.IsWindows() ? null : StartTheWatcher();

    /// <summary>
    /// The job this process and everything it starts are in on Windows. Never closed here: this process holds
    /// the only handle, no child inherits it, and Windows ends all that is in the job when it closes.
    /// </summary>
    private static readonly nint Job = OperatingSystem.IsWindows() ? EnterAJobThatEndsWithThisProcess() : 0;

    /// <summary>
    /// Starts <paramref name="program"/>. On Windows whatever this process starts from the first call on is
    /// tied to it, the programs started elsewhere included; on Unix a program is tied by its process group, so
    /// it has to lead one.
    /// </summary>
    public static Process? Start(ProcessStartInfo program)
    {
        // Read before the start, because reading them is what sets them up.
        if (Watcher is null && Job == 0)
        {
            throw new InvalidOperationException("Nothing would end the program if this process were killed.");
        }

        var process = Process.Start(program);
        if (process is not null)
        {
            Tell("started", process.Id);
        }

        return process;
    }

    /// <summary>Says a program has finished or been stopped, so its number is not held against a later one.</summary>
    public static void Finished(int processId) => Tell("finished", processId);

    private static void Tell(string what, int processId)
    {
        if (Watcher is null)
        {
            return;
        }

        lock (Watcher)
        {
            Watcher.StandardInput.WriteLine(FormattableString.Invariant($"{what} {processId}"));
            Watcher.StandardInput.Flush();
        }
    }

    private static Process StartTheWatcher() =>
        Process.Start(new ProcessStartInfo("perl", ["-e", EndTheGroupsNamedWhenTheInputEnds])
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
        }) ?? throw new InvalidOperationException("perl did not start.");

    // https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects: a process a member starts is a
    // member too, and a job may sit inside another, so the job an agent's work runs in still holds.
    private static nint EnterAJobThatEndsWithThisProcess()
    {
        var job = CreateJobObject(0, 0);
        var limits = new ExtendedLimits { Flags = KillOnJobClose };
        if (job == 0
            || !SetInformationJobObject(job, ExtendedLimitInformation, limits, Marshal.SizeOf<ExtendedLimits>())
            || !AssignProcessToJobObject(job, GetCurrentProcess()))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        return job;
    }

    [LibraryImport("kernel32", EntryPoint = "CreateJobObjectW", SetLastError = true)]
    private static partial nint CreateJobObject(nint attributes, nint name);

    [LibraryImport("kernel32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetInformationJobObject(nint job, int kind, in ExtendedLimits limits, int length);

    [LibraryImport("kernel32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AssignProcessToJobObject(nint job, nint process);

    [LibraryImport("kernel32")]
    private static partial nint GetCurrentProcess();

    /// <summary>JOBOBJECT_EXTENDED_LIMIT_INFORMATION on a 64-bit Windows, of which only the flags are set.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 144)]
    private struct ExtendedLimits
    {
        [FieldOffset(16)]
        public uint Flags;
    }
}
