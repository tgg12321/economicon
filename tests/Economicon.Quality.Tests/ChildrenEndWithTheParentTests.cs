// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using Economicon.Cli;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What a run stopped part-way through its suite leaves behind: on Windows no child of its own, because econ
/// puts itself in a job object every child is in and Windows ends the job with econ
/// (<see cref="ChildrenEndWithThisProcess"/>); elsewhere the child finishes the pass it was measuring, there
/// being nothing to tie it to its parent (goal.md, <c>Done when</c>, item 3). Either way nothing econ did not
/// start is stopped, which the process this test starts beside the run shows.
/// </summary>
[Category("Slow")]
public class ChildrenEndWithTheParentTests
{
    /// <summary>A cold base build measured 4.0 s on the owner's PC (work/bench-ab/progress.md, T5).</summary>
    private static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(2));

    /// <summary>Long enough for a cold econ to start and begin measuring the first scenario of the pair.</summary>
    private static readonly TimeSpan UntilItHasAChild = ChildProcessTimeout.Of(TimeSpan.FromMinutes(2));

    /// <summary>
    /// Windows ends the job as the parent's last handle closes, which is at once, so a child tied to its
    /// parent is gone in milliseconds. Short on purpose, and the one timeout here a slow machine does not
    /// stretch: ending a process is the kernel's work and takes no longer on a two-core runner, while the
    /// pass an untied child would carry on measuring takes longer there, so a fixed second tells the two
    /// cases further apart on a slow machine, not less far. Stretched, it would let an untied child finish
    /// that pass and look as though it had been stopped - which is how this test first passed against the
    /// commit before the job existed (progress.md, T7).
    /// </summary>
    private static readonly TimeSpan UntilTheChildIsGone = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The pair the run measures. The first of them, measured in the first child, is a pass of about three
    /// seconds on the owner's PC, so a child found a quarter of a second into it has seconds of measuring
    /// left: whether it is gone a second after its parent was stopped is what tells the two cases apart. Two
    /// scenarios because a run that selects one measures it in the process it was started in (T2).
    /// </summary>
    private static readonly string[] APairWhoseFirstPassTakesSeconds =
        ["engine:sweep-load", "engine:core-load"];

    private static string _builds = null!;

    [OneTimeSetUp]
    public void MakeAFolderForTheOptimisedBuild() =>
        _builds = Directory.CreateDirectory(
                Path.Combine(
                    TempFolder.Path, "economicon-children-end-with-the-parent", Guid.NewGuid().ToString("N")))
            .FullName;

    [OneTimeTearDown]
    public void RemoveTheOptimisedBuild() => FolderRemoval.Delete(_builds);

    [Test]
    public void ARunStoppedWhileAChildMeasured_LeavesBehindOnlyWhatEconDidNotStart()
    {
        using var folder = ScratchFolder.Create();
        using var besideTheRun = SomethingEconDidNotStart();

        var theChild = TheChildOfARunThatWasThenStopped(folder.PathOf("baselines.jsonl"));

        Assert.That(
            TheChildIsGone(theChild),
            Is.EqualTo(OperatingSystem.IsWindows()),
            "on Windows a child goes with the parent it was started by; elsewhere it finishes its pass");

        // Started by this test and by nothing of econ's, so no job of econ's holds it and nothing econ did
        // stops it (goal.md, Done when, item 3).
        Assert.That(besideTheRun.HasExited, Is.False);
        besideTheRun.Kill(entireProcessTree: false);
        Stopped(theChild);
    }

    // An optimised econ of this commit measuring the pair, stopped itself - and not its tree - as soon as the
    // child measuring the first scenario exists. Answers that child.
    private static Process TheChildOfARunThatWasThenStopped(string baselines)
    {
        var econ = new BaseBuildCache(Worktree.Root, _builds, BuildTimeout).Of("HEAD").Econ;
        string[] asked =
        [
            econ, "bench", "engine", "--baselines", baselines, "--json",
            .. APairWhoseFirstPassTakesSeconds.SelectMany(static scenario => new[] { "--only", scenario }),
        ];
        using var run = Started("dotnet", asked);

        var child = ItsFirstChild(run)
            ?? throw new InvalidOperationException(
                $"the run started no child of its own within {UntilItHasAChild}. It said: {WhatItPrinted(run)}");

        // The parent alone: whether the child goes with it is the whole of what this test reads, so nothing
        // here may stop the child itself.
        run.Kill(entireProcessTree: false);
        run.WaitForExit();
        return child;
    }

    private static Process? ItsFirstChild(Process run)
    {
        Process? child = null;
        SpinWait.SpinUntil(
            () => run.HasExited || (child = TheFirstRunningChildOf(run.Id)) is not null, UntilItHasAChild);
        return child;
    }

    private static Process? TheFirstRunningChildOf(int parent)
    {
        foreach (var id in TheChildrenOf(parent))
        {
            if (Running(id) is { } child)
            {
                return child;
            }
        }

        return null;
    }

    private static bool TheChildIsGone(Process child)
    {
        child.WaitForExit(UntilTheChildIsGone);
        return child.HasExited;
    }

    /// <summary>
    /// A process of this test's own that outlives the run: a shell asked to wait, which nothing of econ's
    /// started and nothing of econ's may stop.
    /// </summary>
    private static Process SomethingEconDidNotStart() =>
        OperatingSystem.IsWindows()
            ? Started("pwsh", ["-NoProfile", "-NonInteractive", "-Command", "Start-Sleep -Seconds 600"])
            : Started("sh", ["-c", "sleep 600"]);

    // The process ids started by the process with this id, asked of this operating system: Windows keeps each
    // process's parent in its own process table, and a Unix shell's pgrep reads the same of its own.
    private static IReadOnlyList<int> TheChildrenOf(int parent) =>
        OperatingSystem.IsWindows()
            ? IdsIn(
                WhatItSaid(
                    "pwsh",
                    [
                        "-NoProfile", "-NonInteractive", "-Command",
                        "(Get-CimInstance Win32_Process -Filter 'ParentProcessId = "
                            + parent.ToString(CultureInfo.InvariantCulture) + "').ProcessId",
                    ]))
            : IdsIn(WhatItSaid("pgrep", ["-P", parent.ToString(CultureInfo.InvariantCulture)]));

    private static IReadOnlyList<int> IdsIn(string said) =>
        [.. said.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(static line => int.TryParse(line, CultureInfo.InvariantCulture, out var id) ? id : 0)
            .Where(static id => id > 0)];

    private static string WhatItSaid(string program, string[] arguments)
    {
        using var asked = Started(program, arguments);
        var said = asked.StandardOutput.ReadToEnd();
        asked.WaitForExit();
        return said;
    }

    private static Process Started(string program, IReadOnlyList<string> arguments)
    {
        var start = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        return Process.Start(start)
            ?? throw new InvalidOperationException($"'{program}' started no process of its own.");
    }

    private static string WhatItPrinted(Process run) =>
        $"'{run.StandardOutput.ReadToEnd()}' and '{run.StandardError.ReadToEnd()}'";

    // Whatever the run left of its child is this test's to clear up: it exists because this test started the
    // run that started it.
    private static void Stopped(Process child)
    {
        if (!child.HasExited)
        {
            child.Kill(entireProcessTree: true);
        }

        child.Dispose();
    }

    private static Process? Running(int id)
    {
        try
        {
            var process = Process.GetProcessById(id);
            return process.HasExited ? null : process;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
