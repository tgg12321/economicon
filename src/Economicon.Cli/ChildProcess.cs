// SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel;
using System.Diagnostics;

namespace Economicon.Cli;

/// <summary>
/// A program econ runs as its own process and reads back: a build to measure, or the git and dotnet a base
/// build is made with. Everything it printed is collected, and a program that outstays its time is stopped
/// rather than waited on for good.
/// </summary>
/// <param name="Program">The program, found on the path.</param>
/// <param name="Arguments">Its arguments, passed one by one so nothing has to be quoted.</param>
internal sealed record ChildProcess(string Program, IReadOnlyList<string> Arguments)
{
    /// <summary>The folder to run it in, or null to run it in econ's own.</summary>
    public string? In { get; init; }

    /// <summary>
    /// No reused MSBuild node, so a build this program runs lets go of its folder when it exits: a node that
    /// stays behind holds the output it wrote, and a throwaway worktree cannot then be removed
    /// (work/bench-ab/progress.md, T5).
    /// </summary>
    public bool WithoutMsBuildNodeReuse { get; init; }

    /// <summary>
    /// Whether the program is an econ that is to measure a whole suite in the process it is started in,
    /// however many scenarios the suite holds (<see cref="BenchInOneProcess"/>). A comparison's passes are
    /// started with it, so both builds measure the suite the same way whichever commit either is of.
    /// </summary>
    public bool MeasuringTheSuiteInOneProcess { get; init; }

    /// <summary>The whole line, so a reader can run it again by hand: most of what makes a failure diagnosable.</summary>
    public string CommandLine => $"{Program} {string.Join(' ', Arguments)}";

    /// <summary>Runs it to its end and answers what it printed.</summary>
    /// <exception cref="TimeoutException">It was still running when its time was up, and was stopped.</exception>
    /// <exception cref="InvalidOperationException">It could not be started (<see cref="Started"/>).</exception>
    public Printed Run(TimeSpan timeout)
    {
        using var child = Started();

        // Both streams are read while the child runs: one that fills a pipe and waits for it to be drained
        // would never exit. Reading ends when the last process holding the output has gone, which can be
        // after the child itself, so one timeout covers the program and its output.
        var standardOutput = child.StandardOutput.ReadToEndAsync();
        var standardError = child.StandardError.ReadToEndAsync();
        try
        {
            Task.WhenAll(child.WaitForExitAsync(), standardOutput, standardError)
                .WaitAsync(timeout)
                .GetAwaiter()
                .GetResult();
        }
        catch (TimeoutException stuck)
        {
            Stop(child);
            throw new TimeoutException($"'{CommandLine}' did not finish within {timeout} and was stopped.", stuck);
        }

        return new Printed(child.ExitCode, standardOutput.Result, standardError.Result);
    }

    /// <summary>Starts it, or says why it could not be started at all.</summary>
    /// <exception cref="InvalidOperationException">
    /// The program is not on this machine, or the folder to run it in is not there. Either is an engine error
    /// a verb can report, rather than a Win32Exception out of the top of econ
    /// (work/bench-ab/progress.md, T5, follow-ups).
    /// </exception>
    private Process Started()
    {
        // Before the child exists, so there is no moment in which a child of this run is not tied to it: on
        // Windows a process started by a process in a job is in that job, and this is where econ's job is
        // made (T7).
        ChildrenEndWithThisProcess.Arranged();
        try
        {
            return Process.Start(StartInfo())
                ?? throw new InvalidOperationException($"'{CommandLine}' started no process of its own.");
        }
        catch (Win32Exception cannotStart)
        {
            throw new InvalidOperationException(
                $"'{Program}' could not be started: {cannotStart.Message}. Command: {CommandLine}"
                + $"{(In is null ? string.Empty : $", in '{In}'")}.",
                cannotStart);
        }
    }

    // On Windows everything the program started goes with it, so nothing of a run that was given up on keeps
    // working beside the next one. On Unix only the child: the runtime's tree kill sends SIGSTOP before
    // SIGKILL, and a stopped member of a process group that is then orphaned makes macOS signal SIGHUP and
    // SIGCONT to every process in that group - which econ's own shell and its ancestors are in, and which is
    // how the same call took CI's macOS job down (work/m0-build-guarantees/progress.md, *The macOS hang*).
    // A bench pass starts nothing itself, so there is nothing under it to miss (questions.md, A7).
    private static void Stop(Process child) => child.Kill(entireProcessTree: OperatingSystem.IsWindows());

    private ProcessStartInfo StartInfo()
    {
        var start = new ProcessStartInfo(Program)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        if (In is not null)
        {
            start.WorkingDirectory = In;
        }

        if (WithoutMsBuildNodeReuse)
        {
            start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        }

        if (MeasuringTheSuiteInOneProcess)
        {
            start.Environment[BenchInOneProcess.Variable] = "1";
        }

        foreach (var argument in Arguments)
        {
            start.ArgumentList.Add(argument);
        }

        return start;
    }
}
