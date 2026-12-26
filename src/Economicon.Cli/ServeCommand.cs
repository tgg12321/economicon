// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core.Jobs;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ serve &lt;scenario&gt;</c>: builds the scenario's world as <c>econ run</c> does and then,
/// instead of running its ticks, hosts it for control clients and lets them drive it. The world waits at
/// tick 0 until one of them asks it to move, and the run folder is finished when one asks it to stop.
/// <see cref="Program"/> dispatches to it.
/// </summary>
internal static class ServeCommand
{
    internal static int Run(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, ModuleCatalog catalog,
        OpenViews[] views, OpenScreen? screen)
    {
        if (!TheCommandLine(options, out var line))
        {
            error.WriteLine($"Usage: {Verbs.Serve.Usage}. Got: econ serve {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        ScenarioFile scenario;
        ScenarioModules modules;
        try
        {
            scenario = ScenarioFile.ReadFrom(line.Scenario);

            // The code its packs carry first, as econ run reads it (RunCommand): a world whose module comes
            // off a mod's pack is served the same way it is run, or a code mod could not be served at all.
            modules = ScenarioCode.AddedTo(catalog, scenario, time);

            // Looked up and not made: a scenario naming a module the catalog has not is refused before a
            // run folder exists, as econ run refuses it.
            modules.Catalog.RefuseWhatItHasNot(scenario);
        }
        catch (InvalidOperationException refused)
        {
            error.WriteLine(refused.Message);
            return ExitCode.UsageError;
        }

        return ServeTheScenario(scenario, modules, views, screen, line, output, error, time);
    }

    private static int ServeTheScenario(
        ScenarioFile scenario, ScenarioModules modules, OpenViews[] views, OpenScreen? screen, RunOptions line,
        TextWriter output, TextWriter error, TimeProvider time)
    {
        using var jobs = new JobScheduler(line.JobThreads ?? scenario.Settings.WorkerThreads ?? JobThreads.Default);

        // Installed before the world is built, as econ run installs it: what ends the process from here on
        // is the guard and not the runtime (TheCrashGuardOfTheRun).
        var ticks = new TheTickTheRunReached();
        using var guard = TheCrashGuardOfTheRun.InstalledFor(line.Reports, time, ticks);
        var folder = RunFolder.New(line.RunsFolder, time);
        ScenarioRun run;

        // What cannot be built from the modules the scenario named is wrong with the scenario, whether its
        // world was going to be run or served (RunCommand says the same of the same two failures).
        try
        {
            run = ScenarioRun.Start(
                scenario, modules.Catalog, folder, time, jobs, line.WritesTrace, line.CapturesHitches,
                watchesPacks: true, codeLoadNanoseconds: modules.LoadNanoseconds, hashedCode: modules.Hashed);
        }
        catch (WorldLoadException cannotLoad)
        {
            error.WriteLine($"Cannot serve '{scenario.Path}': {cannotLoad.Message}");
            return ExitCode.UsageError;
        }
        catch (InvalidOperationException claimsWhatIsNotThere)
        {
            error.WriteLine(claimsWhatIsNotThere.Message);
            return ExitCode.UsageError;
        }

        using (run)
        using (var served = new ServedWorld(run, error, views, screen: screen))
        {
            TheCrashGuardOfTheRun.WhatThisServeIs(guard, ticks, run, served.Token);
            if (line.FailsOnPurpose)
            {
                FailTheServeOnPurpose(served);
            }

            if (!line.AnswersInJson)
            {
                // Said before the serve begins, because a client can connect the moment it does. With
                // --json nothing is said until the serve ends, so the answer is the one JSON line a verb
                // prints; the connection file in the run folder is how a client finds the address anyway.
                output.WriteLine($"Serving '{scenario.Name}' at {served.Endpoint}");
                output.WriteLine($"Run {run.Folder.RunId} at {run.Folder.Path}");
            }

            served.Serve();
            return TheRunItLeaves(run, scenario, served, line, output);
        }
    }

    // A serve asked on its command line to fail: the connection file is written first, so that the token
    // the serve was guarded with is one a reader of the report can look for, and a serve that fails here
    // never withdraws it. The failure carries the token, which is what an error quoting the request it was
    // answering would do: a report of it must hold the failure and not the token.
    private static void FailTheServeOnPurpose(ServedWorld served)
    {
        served.OpenTheServe();
        FailOnPurpose.NowCarrying(served.Token);
    }

    private static int TheRunItLeaves(
        ScenarioRun run, ScenarioFile scenario, ServedWorld served, RunOptions line, TextWriter output)
    {
        var exitCode = run.Finish();
        if (line.AnswersInJson)
        {
            JsonAnswer.Write(
                output,
                JsonSerializer.Serialize(RunSummary.Of(run, scenario), EconJsonContext.Default.RunSummary));
        }
        else
        {
            output.WriteLine(FormattableString.Invariant(
                $"Served '{scenario.Name}' to tick {run.TicksRun}. {(run.Passed ? "Pass" : "Fail")}."));
        }

        // A serve that lost its listener never got the request that would have ended it: the run folder is
        // whole, but the world was not served to the end, which is the engine's failure and not a claim's.
        return served.Failed is null ? exitCode : ExitCode.EngineError;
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
