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
        try
        {
            scenario = ScenarioFile.ReadFrom(line.Scenario);

            // Looked up and not made: a scenario naming a module the catalog has not is refused before a
            // run folder exists, and the run then builds a module of its own for every world it plays.
            catalog.RefuseWhatItHasNot(scenario);
        }
        catch (InvalidOperationException refused)
        {
            error.WriteLine(refused.Message);
            return ExitCode.UsageError;
        }

        return RunTheScenario(scenario, catalog, line, output, error, time);
    }

    private static int RunTheScenario(
        ScenarioFile scenario, ModuleCatalog catalog, RunOptions line, TextWriter output, TextWriter error,
        TimeProvider time)
    {
        using var jobs = new JobScheduler(line.JobThreads ?? scenario.Settings.WorkerThreads ?? JobThreads.Default);
        var folder = RunFolder.New(line.RunsFolder, time);
        ScenarioRun run;

        // A world that cannot be built from the modules the scenario named is a scenario that cannot run: the
        // modules are its own, so what is wrong with them is wrong with the file.
        try
        {
            run = ScenarioRun.Start(
                scenario, catalog, folder, time, jobs, line.WritesTrace, line.CapturesHitches);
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
        SayWhatWasBroken(run, scenario.Settings.PageSize, output);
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

    // Bounded as the claims are: a page of the rules the world broke and then how many there were in all.
    // Every one of them is in report.json whatever is printed.
    private static void SayWhatWasBroken(ScenarioRun run, int pageSize, TextWriter output)
    {
        var broken = run.BrokenRules;
        for (var i = 0; i < broken.Count && i < pageSize; i++)
        {
            var failure = broken[i];
            var where = failure.Source == failure.Invariant
                ? FormattableString.Invariant($"of module '{failure.Module}'")
                : FormattableString.Invariant($"in '{failure.Source}' of module '{failure.Module}'");
            output.WriteLine(FormattableString.Invariant(
                $"Rule '{failure.Invariant}' {where} broke on tick {failure.Tick}: {failure.Message}"));
        }

        if (broken.Count > pageSize)
        {
            output.WriteLine(FormattableString.Invariant(
                $"{broken.Count} rules broke, {pageSize} of them listed."));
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

    private static bool TheCommandLine(string[] options, out RunOptions line)
    {
        line = new RunOptions();
        var rest = options.AsSpan();
        while (rest.Length > 0)
        {
            var took = line.Take(rest);
            if (took == 0)
            {
                return false;
            }

            rest = rest[took..];
        }

        return line.Scenario.Length > 0;
    }
}
