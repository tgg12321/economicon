// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ run &lt;scenario&gt;</c>: reads the scenario file, builds its world from the modules the
/// catalog has for the ones it names, runs its ticks, and leaves a run folder holding the report, the log
/// and the trace it was asked for. <see cref="Program"/> dispatches to it.
/// </summary>
internal static class RunCommand
{
    /// <summary>The usage line, which is also what an option the verb does not know is answered with.</summary>
    public const string Usage = "Usage: econ run <scenario> [--runs <folder>] [--trace]";

    internal static int Run(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, ModuleCatalog catalog)
    {
        if (!TheCommandLine(options, out var path, out var runsFolder, out var writesTrace))
        {
            error.WriteLine($"{Usage}. Got: econ run {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        ScenarioFile scenario;
        IModule[] modules;
        try
        {
            scenario = ScenarioFile.ReadFrom(path);
            modules = catalog.Build(scenario);
        }
        catch (InvalidOperationException refused)
        {
            error.WriteLine(refused.Message);
            return ExitCode.UsageError;
        }

        return RunTheScenario(scenario, modules, runsFolder, writesTrace, output, error, time);
    }

    private static int RunTheScenario(
        ScenarioFile scenario, IModule[] modules, string runsFolder, bool writesTrace, TextWriter output,
        TextWriter error, TimeProvider time)
    {
        using var jobs = new JobScheduler(JobThreads.Default);
        var folder = RunFolder.New(runsFolder, time);
        ScenarioRun run;

        // A world that cannot be built from the modules the scenario named is a scenario that cannot run: the
        // modules are its own, so what is wrong with them is wrong with the file.
        try
        {
            run = ScenarioRun.Start(scenario, modules, folder, time, jobs, writesTrace);
        }
        catch (WorldLoadException cannotLoad)
        {
            error.WriteLine($"Cannot run '{scenario.Path}': {cannotLoad.Message}");
            return ExitCode.UsageError;
        }

        using (run)
        {
            for (var tick = 0; tick < scenario.Ticks && run.AdvanceTick(); tick++)
            {
                // Every tick's own work is the run's: it records what the tick cost and writes the hash of a
                // checkpoint into the report as it goes.
            }

            var exitCode = run.Finish();
            Say(run, scenario, output);
            return exitCode;
        }
    }

    // Without --json for now: T4 gives the verb its bounded JSON summary, and both print the same facts.
    private static void Say(ScenarioRun run, ScenarioFile scenario, TextWriter output)
    {
        var ticks = FormattableString.Invariant(
            $"{run.TicksRun} of {scenario.Ticks} ticks of {run.SystemCount} systems, seed {scenario.Seed.Value}");
        output.WriteLine($"Ran '{scenario.Name}': {ticks}. {(run.Passed ? "Pass" : "Fail")}.");
        output.WriteLine($"Run {run.Folder.RunId} written to {run.Folder.Path}");
        foreach (var error in run.Errors)
        {
            var where = FormattableString.Invariant(
                $"tick {error.Tick} in system '{error.System}' of module '{error.Module}'");
            output.WriteLine($"Engine error at {where}: {error.Message}");
        }
    }

    private static bool TheCommandLine(
        string[] options, out string path, out string runsFolder, out bool writesTrace)
    {
        path = "";
        runsFolder = Program.DefaultRunsFolder;
        writesTrace = false;
        var rest = options.AsSpan();
        while (rest.Length > 0)
        {
            switch (rest)
            {
                case ["--trace", ..]:
                    writesTrace = true;
                    rest = rest[1..];
                    break;
                case ["--runs", var folder, ..]:
                    runsFolder = folder;
                    rest = rest[2..];
                    break;
                case [var named, ..] when !named.StartsWith('-') && path.Length == 0:
                    path = named;
                    rest = rest[1..];
                    break;
                default:
                    return false;
            }
        }

        return path.Length > 0;
    }
}
