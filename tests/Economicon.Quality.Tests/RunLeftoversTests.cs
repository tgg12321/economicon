// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What an unattended run leaves on the owner's PC: nothing. scripts/agent-job.ps1 puts a run in a Windows job
/// of its own, so whatever it started ends with it, and ends what a finished session left behind before the
/// next one starts. Other systems have no such job, and there the calls do nothing.
/// </summary>
public class RunLeftoversTests
{
    private static readonly TimeSpan RunTimeout = TimeSpan.FromMinutes(1);

    private const string StartARunWithALeftover = """
        $ErrorActionPreference = 'Stop'
        . ./scripts/agent-job.ps1
        Enter-RunJob
        if (-not $IsWindows) { "$(@(Stop-RunLeftovers).Count) ended"; exit 0 }
        $left = Start-Process pwsh -ArgumentList '-NoProfile', '-Command', '"Start-Sleep 120"' -PassThru -WindowStyle Hidden
        """;

    [Test]
    public async Task EnterRunJob_WhenTheRunEnds_EndsWhatItLeftRunning()
    {
        var run = await RunAsync(StartARunWithALeftover + "\n$left.Id");
        if (!OperatingSystem.IsWindows())
        {
            Assert.That(run.Output.Trim(), Is.EqualTo("0 ended"));
            return;
        }

        Assert.That(EndedByItself(int.Parse(run.Output.Trim(), CultureInfo.InvariantCulture)), Is.True);
    }

    [Test]
    public async Task StopRunLeftovers_BetweenTwoSessions_EndsThemAndLetsTheRunGoOn()
    {
        var run = await RunAsync(
            StartARunWithALeftover
            + """

            $null = Stop-RunLeftovers -GraceSeconds 0
            $null = $left.WaitForExit(10000)
            if ($left.HasExited) { "1 ended" } else { $left.Kill(); "it is still running" }
            """);

        Assert.That(run.Output.Trim(), Is.EqualTo(OperatingSystem.IsWindows() ? "1 ended" : "0 ended"));
    }

    private static async Task<CommandResult> RunAsync(string script)
    {
        var run = await Command.RunAsync(Worktree.Root, RunTimeout, "pwsh", "-NoProfile", "-Command", script);
        Assert.That(run.ExitCode, Is.Zero, run.Output);
        return run;
    }

    // Whether the process is gone, or goes within ten seconds; one that stays is ended here.
    private static bool EndedByItself(int processId)
    {
        Process leftover;
        try
        {
            leftover = Process.GetProcessById(processId);
        }
        catch (ArgumentException)
        {
            return true;
        }

        using (leftover)
        {
            if (leftover.WaitForExit(TimeSpan.FromSeconds(10)))
            {
                return true;
            }

            leftover.Kill();
            return false;
        }
    }
}
