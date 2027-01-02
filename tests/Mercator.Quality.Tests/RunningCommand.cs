// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.ObjectModel;
using System.Diagnostics;

namespace Mercator.Quality.Tests;

/// <summary>
/// A program started and left running, for a test that has something of its own to do while it runs (another
/// process to start, a file to hold open). Waiting on it reports what it printed; disposing it stops it, with
/// every process it started, unless it was waited on to its end, so no test leaves one behind. One whose test
/// host is killed before it can dispose anything is ended by <see cref="ProgramsLeftRunning"/>.
/// </summary>
internal sealed class RunningCommand : IDisposable
{
    /// <summary>How long a kill is given to take effect before a test goes on without waiting further.</summary>
    private static readonly TimeSpan UntilAKilledProgramIsGone = TimeSpan.FromSeconds(10);

    private readonly Process _process;
    private readonly ProgramOutput _standardOutput;
    private readonly ProgramOutput _standardError;
    private readonly string _commandLine;

    // Whether the program and everything holding its output have ended by themselves. The program having
    // exited is not enough: what it started can still be running then.
    private bool _ended;

    private RunningCommand(Process process, string commandLine)
    {
        _process = process;
        _commandLine = commandLine;
        _standardOutput = new ProgramOutput(process.StandardOutput);
        _standardError = new ProgramOutput(process.StandardError);
    }

    /// <summary>
    /// Starts <paramref name="program"/>, with <paramref name="environment"/> set in it on top of what this
    /// process passes on, for a test that has to tell the program something about the machine it will read.
    /// </summary>
    public static RunningCommand Start(
        string workingDirectory,
        string program,
        string[] arguments,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        var process = ProgramsLeftRunning.Start(StartInfoFor(workingDirectory, program, arguments, environment))
            ?? throw new InvalidOperationException($"{program} did not start.");
        return new RunningCommand(process, $"{program} {string.Join(' ', arguments)}");
    }

    /// <summary>
    /// Kills the program by its process id, as anything outside it would, and returns once it is gone: no
    /// code of its own runs, which is the crash no engine can catch a report of.
    /// </summary>
    public void KillByProcessId()
    {
        using var running = Process.GetProcessById(_process.Id);
        running.Kill();
        _process.WaitForExit();
    }

    public async Task<CommandResult> WaitAsync(TimeSpan timeout)
    {
        try
        {
            // Reading ends when the last process holding the output has gone, which can be after the program
            // itself, so the timeout covers both.
            await Task.WhenAll(_process.WaitForExitAsync(), _standardOutput.Whole, _standardError.Whole).WaitAsync(timeout);
            _ended = true;
        }
        catch (TimeoutException stuck)
        {
            var found = FoundWhenItsTimeWasUp();
            StopWithItsChildren(_process);
            throw new TimeoutException(
                $"{_commandLine} was stopped after {timeout}, when {found}. "
                + $"It had printed: {await PrintedBeforeItWasStoppedAsync()}",
                stuck);
        }

        return new CommandResult(_process.ExitCode, await _standardOutput.Whole, await _standardError.Whole);
    }

    private string FoundWhenItsTimeWasUp()
    {
        var program = _process.HasExited
            ? $"it had ended by itself with {_process.ExitCode}"
            : $"it ({_process.Id}) still ran";
        return OperatingSystem.IsWindows()
            ? $"{program} and these ran below the test program: {ProcessTable.Now().StartedBelow(Environment.ProcessId)}"
            : program;
    }

    private async Task<string> PrintedBeforeItWasStoppedAsync()
    {
        try
        {
            await Task.WhenAll(_standardOutput.Whole, _standardError.Whole).WaitAsync(UntilAKilledProgramIsGone);
            return PrintedSoFar;
        }
        catch (TimeoutException)
        {
            return $"{PrintedSoFar} (its output is still held by: {await HoldersOfItsOutputAsync()})";
        }
    }

    private string PrintedSoFar => string.Join(Environment.NewLine, _standardOutput.SoFar, _standardError.SoFar);

    private async Task<string> HoldersOfItsOutputAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            return "a program outside its process group";
        }

        // Asked on another thread: a read that starts after the cancelled one would keep the question waiting.
        var holders = Task.Run(() => new[] { _standardOutput, _standardError }
            .SelectMany(output => ProcessTable.HoldersOfTheOtherEndOf(output.Pipe))
            .Distinct()
            .ToArray());
        try
        {
            return ProcessTable.Now().Named(await holders.WaitAsync(UntilAKilledProgramIsGone));
        }
        catch (Exception unanswered) when (unanswered is TimeoutException or InvalidOperationException)
        {
            return $"a program that could not be named ({unanswered.Message})";
        }
    }

    public void Dispose()
    {
        if (!_ended)
        {
            StopWithItsChildren(_process);

            // Waited for: a killed program still holds the files it had open until the operating system has
            // finished with it, and a test that cleans up the folder it was working in cannot have that.
            _process.WaitForExit(UntilAKilledProgramIsGone);
        }

        ProgramsLeftRunning.Finished(_process.Id);
        _process.Dispose();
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

    private static ProcessStartInfo StartInfoFor(
        string workingDirectory,
        string program,
        string[] arguments,
        IReadOnlyDictionary<string, string>? environment)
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
            foreach (var argument in ProgramsLeftRunning.AsLeaderOfItsOwnGroup(program))
            {
                startInfo.ArgumentList.Add(argument);
            }
        }

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        // Error codes are never translated, but the text the tests read after them is.
        startInfo.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";

        // No reused MSBuild node, for any build the program runs. With nodes and the compiler server both
        // shared, a run that had to start them waited out its whole timeout on Windows: something it started
        // outlived it holding its output open (progress.md, T7). With the compiler server alone it does not
        // (progress.md, T12), so that one stays shared: a build that finds it running skips starting a
        // compiler and its analyzers cold, which was most of the time these builds took. Stopping a program
        // stops a compiler server it started (checked on Windows, where the server is the build's child; on
        // Unix it stays in the program's process group, which is what is killed, and that was not run); a
        // build that was using it then compiles by itself.
        startInfo.Environment["MSBUILDDISABLENODEREUSE"] = "1";

        foreach (var (name, value) in environment ?? ReadOnlyDictionary<string, string>.Empty)
        {
            startInfo.Environment[name] = value;
        }

        return startInfo;
    }
}
