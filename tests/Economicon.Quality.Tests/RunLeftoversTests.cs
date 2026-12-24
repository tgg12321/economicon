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
        $how = if ($IsWindows) { @{ WindowStyle = 'Hidden' } } else { @{ RedirectStandardOutput = '/dev/null' } }
        $left = Start-Process pwsh -ArgumentList '-NoProfile', '-Command', '"Start-Sleep 120"' -PassThru @how
        $left.Id
        """;

    [Test]
    public async Task EnterRunJob_WhenTheRunEnds_EndsWhatItLeftRunning()
    {
        var run = await RunAsync(StartARunWithALeftover);

        var leftover = int.Parse(run.Output.Trim(), CultureInfo.InvariantCulture);
        AssertThatOnlyOtherSystemsKeep(leftover);
    }

    [Test]
    public async Task StopRunLeftovers_BetweenTwoSessions_EndsThemAndLetsTheRunGoOn()
    {
        var run = await RunAsync(
            StartARunWithALeftover
            + """

            $null = Stop-RunLeftovers -GraceSeconds 0
            $null = $left.WaitForExit(10000)
            "ended $($left.HasExited)"
            if (-not $left.HasExited) { $left.Kill() }
            """);

        Assert.That(run.Output, Does.Contain($"ended {OperatingSystem.IsWindows()}"));
    }

    private static async Task<CommandResult> RunAsync(string script)
    {
        var run = await Command.RunAsync(Worktree.Root, RunTimeout, "pwsh", "-NoProfile", "-Command", script);
        Assert.That(run.ExitCode, Is.Zero, run.Output);
        return run;
    }

    private static void AssertThatOnlyOtherSystemsKeep(int processId)
    {
        Process leftover;
        try
        {
            leftover = Process.GetProcessById(processId);
        }
        catch (ArgumentException)
        {
            Assert.That(OperatingSystem.IsWindows(), Is.True, "nothing but Windows ends the leftover");
            return;
        }

        using (leftover)
        {
            var ended = leftover.WaitForExit(TimeSpan.FromSeconds(10));
            if (!ended)
            {
                leftover.Kill();
            }

            Assert.That(ended, Is.EqualTo(OperatingSystem.IsWindows()));
        }
    }
}
