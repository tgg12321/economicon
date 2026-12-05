// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;

namespace Economicon.Quality.Tests;

/// <summary>
/// Runs a program to its end and reports what it printed. When its time is up the program is stopped with
/// every process it started, so no test can hang on one or leave one behind.
/// </summary>
internal static class Command
{
    public static async Task<CommandResult> RunAsync(
        string workingDirectory, TimeSpan timeout, string program, params string[] arguments)
    {
        using var process = Process.Start(StartInfoFor(workingDirectory, program, arguments))
            ?? throw new InvalidOperationException($"{program} did not start.");
        var standardOutput = process.StandardOutput.ReadToEndAsync();
        var standardError = process.StandardError.ReadToEndAsync();
        try
        {
            // Reading ends when the last process holding the output has gone, which can be after the program
            // itself, so the timeout covers both.
            await Task.WhenAll(process.WaitForExitAsync(), standardOutput, standardError).WaitAsync(timeout);
        }
        catch (TimeoutException stuck)
        {
            StopWithItsChildren(process);
            throw new TimeoutException($"{program} {string.Join(' ', arguments)} was stopped after {timeout}.", stuck);
        }

        return new CommandResult(process.ExitCode, await standardOutput, await standardError);
    }

    // A build works through child processes, which outlive it if only it is killed.
    private static void StopWithItsChildren(Process program)
    {
        if (OperatingSystem.IsWindows())
        {
            program.Kill(entireProcessTree: true);
            return;
        }

        // Not Kill(entireProcessTree) here: on Unix it stops each process (SIGSTOP) before killing it, inside
        // the test host's own process group, and with it the macOS CI job hung (progress.md, T4). The program
        // leads a process group of its own instead (StartInfoFor), and one signal kills the group.
        using var kill = Process.Start("perl", ["-e", "kill '-KILL', @ARGV", $"{program.Id}"]);
        kill.WaitForExit();
    }

    private static ProcessStartInfo StartInfoFor(string workingDirectory, string program, string[] arguments)
    {
        var startInfo = new ProcessStartInfo(OperatingSystem.IsWindows() ? program : "perl")
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        if (!OperatingSystem.IsWindows())
        {
            // perl makes itself the leader of a new process group, then becomes the program (same process id).
            startInfo.ArgumentList.Add("-e");
            startInfo.ArgumentList.Add("setpgrp(0, 0); exec @ARGV; die qq(cannot start @ARGV: $!)");
            startInfo.ArgumentList.Add(program);
        }

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        // Error codes are never translated, but the text the tests read after them is.
        startInfo.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";

        // No reused MSBuild node and no shared compiler server, for any build the program runs. A server the
        // program starts outlives it holding its output open, so the run would wait out its whole timeout
        // (measured: progress.md, T7); and without one, stopping the program with its children stops all of
        // the build and nothing that serves another.
        startInfo.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        startInfo.Environment["UseSharedCompilation"] = "false";
        return startInfo;
    }
}
