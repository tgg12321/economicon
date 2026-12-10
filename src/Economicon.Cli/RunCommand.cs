// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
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
    internal static int Run(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, ModuleCatalog catalog)
    {
        if (!TheCommandLine(options, out var line))
        {
            error.WriteLine($"Usage: {Verbs.Run.Usage}. Got: econ run {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        ScenarioFile scenario;
        IModule[] modules;
        try
        {
            scenario = ScenarioFile.ReadFrom(line.Scenario);
            modules = catalog.Build(scenario);
        }
        catch (InvalidOperationException refused)
        {
            error.WriteLine(refused.Message);
            return ExitCode.UsageError;
        }

        return RunTheScenario(scenario, modules, line, output, error, time);
    }

    private static int RunTheScenario(
        ScenarioFile scenario, IModule[] modules, RunCommandLine line, TextWriter output, TextWriter error,
        TimeProvider time)
    {
        using var jobs = new JobScheduler(line.JobThreads);
        var folder = RunFolder.New(line.RunsFolder, time);
        ScenarioRun run;

        // A world that cannot be built from the modules the scenario named is a scenario that cannot run: the
        // modules are its own, so what is wrong with them is wrong with the file.
        try
        {
            run = ScenarioRun.Start(
                scenario, modules, folder, time, jobs, line.WritesTrace, line.CapturesHitches);
        }
        catch (WorldLoadException cannotLoad)
        {
            error.WriteLine($"Cannot run '{scenario.Path}': {cannotLoad.Message}");
            return ExitCode.UsageError;
        }
        catch (InvalidOperationException claimsWhatIsNotThere)
        {
            // A claim about state the world has not is wrong with the scenario file, as a module it does not
            // have is: the message already names the file, the selector and the part that is wrong.
            error.WriteLine(claimsWhatIsNotThere.Message);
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
            if (line.AnswersInJson)
            {
                JsonAnswer.Write(
                    output,
                    JsonSerializer.Serialize(RunSummary.Of(run, scenario), EconJsonContext.Default.RunSummary));
            }
            else
            {
                Say(run, scenario, output);
            }

            return exitCode;
        }
    }

    // The same facts the JSON summary holds, for a person to read, and bounded the same way.
    private static void Say(ScenarioRun run, ScenarioFile scenario, TextWriter output)
    {
        var ticks = FormattableString.Invariant(
            $"{run.TicksRun} of {scenario.Ticks} ticks of {run.SystemCount} systems, seed {scenario.Seed.Value}");
        output.WriteLine($"Ran '{scenario.Name}': {ticks}. {(run.Passed ? "Pass" : "Fail")}.");
        output.WriteLine($"Run {run.Folder.RunId} written to {run.Folder.Path}");
        SayWhatDidNotHold(run, scenario.Settings.PageSize, output);
        foreach (var error in run.Errors)
        {
            var where = FormattableString.Invariant(
                $"tick {error.Tick} in system '{error.System}' of module '{error.Module}'");
            output.WriteLine($"Engine error at {where}: {error.Message}");
        }
    }

    // Bounded (.claude/rules/visibility.md): a page of the claims that did not hold and then how many there
    // were in all, so a scenario of a thousand claims does not fill a shell with them. Every claim is in
    // report.json whatever is printed.
    private static void SayWhatDidNotHold(ScenarioRun run, int pageSize, TextWriter output)
    {
        var failed = 0;
        foreach (var claim in run.Claims)
        {
            if (claim.Held)
            {
                continue;
            }

            failed++;
            if (failed <= pageSize)
            {
                output.WriteLine($"Claim '{claim.Selector}' {Said(claim)}");
            }
        }

        if (failed > 0)
        {
            output.WriteLine(FormattableString.Invariant(
                $"{failed} of {run.Claims.Length} claims did not hold, {int.Min(failed, pageSize)} of them listed."));
        }
    }

    private static string Said(JudgedAssertion claim)
    {
        if (claim.Judged)
        {
            return FormattableString.Invariant(
                $"at tick {claim.Tick}: expected {AssertedValue.Written(claim.Kind, claim.Expected)}, was {AssertedValue.Written(claim.Kind, claim.Actual)}");
        }

        return claim.Reached
            ? FormattableString.Invariant(
                $"at tick {claim.Tick}: expected {AssertedValue.Written(claim.Kind, claim.Expected)}, and that state was not in the world")
            : FormattableString.Invariant($"was never judged: the run did not reach tick {claim.Tick}");
    }

    private static bool TheCommandLine(string[] options, out RunCommandLine line)
    {
        var path = "";
        var runsFolder = Program.DefaultRunsFolder;
        var jobThreads = JobThreads.Default;
        var writesTrace = false;

        // On unless the command line says otherwise, as the world's store access check is: a run of econ run
        // is a development run, and a run whose numbers are being measured turns it off (goal.md, Debug runs).
        var capturesHitches = true;
        var answersInJson = false;
        var rest = options.AsSpan();
        while (rest.Length > 0)
        {
            switch (rest)
            {
                case ["--json", ..]:
                    answersInJson = true;
                    rest = rest[1..];
                    break;
                case ["--trace", ..]:
                    writesTrace = true;
                    rest = rest[1..];
                    break;
                case ["--hitches", ..]:
                    capturesHitches = true;
                    rest = rest[1..];
                    break;
                case ["--no-hitches", ..]:
                    capturesHitches = false;
                    rest = rest[1..];
                    break;
                case ["--runs", var folder, ..]:
                    runsFolder = folder;
                    rest = rest[2..];
                    break;
                case ["--threads", var count, ..] when Program.IsAThreadCount(count, out jobThreads):
                    rest = rest[2..];
                    break;
                case [var named, ..] when !named.StartsWith('-') && path.Length == 0:
                    path = named;
                    rest = rest[1..];
                    break;
                default:
                    line = default;
                    return false;
            }
        }

        line = new RunCommandLine(path, runsFolder, jobThreads, writesTrace, capturesHitches, answersInJson);
        return path.Length > 0;
    }

    /// <summary>
    /// What the verb was told: the scenario file, where to write its run folder, how many threads its
    /// systems may split their work across, whether to leave a trace, whether to capture the ticks that go
    /// over the scenario's hitch budget, and whether to answer in JSON.
    /// </summary>
    private readonly record struct RunCommandLine(
        string Scenario, string RunsFolder, int JobThreads, bool WritesTrace, bool CapturesHitches,
        bool AnswersInJson);
}
