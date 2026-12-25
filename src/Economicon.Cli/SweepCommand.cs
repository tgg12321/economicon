// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ sweep &lt;scenario&gt; --seeds a..b</c>: the same scenario run once per seed, all in
/// one process on one worker pool, each world leaving a run folder of its own and all of them summed into
/// one report. <see cref="Program"/> dispatches to it.
/// </summary>
internal static class SweepCommand
{
    internal static int Run(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, ModuleCatalog catalog)
    {
        if (!TheCommandLine(options, out var line))
        {
            error.WriteLine($"Usage: {Verbs.Sweep.Usage}. Got: econ sweep {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        ScenarioFile scenario;
        try
        {
            scenario = ScenarioFile.ReadFrom(line.Options.Scenario);

            // Looked up once, before a folder is made: a scenario naming a module the catalog has not could
            // run for no seed, so it is refused as one scenario and not once per world. Each world then gets
            // modules of its own.
            catalog.RefuseWhatItHasNot(scenario);
        }
        catch (InvalidOperationException refused)
        {
            error.WriteLine(refused.Message);
            return ExitCode.UsageError;
        }

        return SweepTheSeeds(scenario, line, output, error, time, catalog);
    }

    private static int SweepTheSeeds(
        ScenarioFile scenario, SweepCommandLine line, TextWriter output, TextWriter error, TimeProvider time,
        ModuleCatalog catalog)
    {
        // Installed before the first world is built, as econ run installs it: what ends the process from
        // here on is the guard and not the runtime (TheCrashGuardOfTheRun). A sweep's worlds come and go,
        // so the tick a report names is the one the world now running has reached.
        var ticks = new TheTickTheRunReached();
        using var guard = TheCrashGuardOfTheRun.InstalledFor(line.Options.Reports, time, ticks);
        using var sweep = SweepRun.Opened(scenario, line.Seeds, line.Options, time, catalog);
        if (line.Options.FailsOnPurpose)
        {
            FailOnPurpose.Now();
        }

        var totals = SweepTotals.None;
        var page = new List<SweptWorld>();
        try
        {
            for (var seed = line.Seeds.From; ; seed++)
            {
                var world = sweep.RunTheWorld(seed);
                totals = totals.And(world);
                if (totals.Worlds > line.Skipped && page.Count < scenario.Settings.PageSize)
                {
                    page.Add(world);
                }

                if (seed == line.Seeds.To)
                {
                    break;
                }
            }
        }
        catch (WorldLoadException cannotLoad)
        {
            // True of every seed, so it is the scenario that cannot run and not this world.
            error.WriteLine($"Cannot sweep '{scenario.Path}': {cannotLoad.Message}");
            return ExitCode.UsageError;
        }
        catch (InvalidOperationException claimsWhatIsNotThere)
        {
            // A claim about state no world of the scenario has: the message names the file, the selector and
            // the part that is wrong.
            error.WriteLine(claimsWhatIsNotThere.Message);
            return ExitCode.UsageError;
        }

        sweep.Finish(totals);
        Answer(sweep, scenario, line, totals, page, output);
        return TheCodeEarnedBy(totals);
    }

    private static void Answer(
        SweepRun sweep, ScenarioFile scenario, SweepCommandLine line, SweepTotals totals,
        IReadOnlyList<SweptWorld> page, TextWriter output)
    {
        if (line.Options.AnswersInJson)
        {
            JsonAnswer.Write(
                output,
                JsonSerializer.Serialize(
                    SweepSummary.Of(sweep, scenario, line.Seeds, totals, line.Skipped, page),
                    EconJsonContext.Default.SweepSummary));
            return;
        }

        Say(sweep, scenario, line, totals, page, output);
    }

    // The same facts the JSON summary holds, for a person to read, and bounded the same way.
    private static void Say(
        SweepRun sweep, ScenarioFile scenario, SweepCommandLine line, SweepTotals totals,
        IReadOnlyList<SweptWorld> page, TextWriter output)
    {
        output.WriteLine(FormattableString.Invariant(
            $"Swept '{scenario.Name}' over seeds {line.Seeds}: {totals.Worlds} worlds of {scenario.Ticks} ticks. {(totals.Pass ? "Pass" : "Fail")}."));
        output.WriteLine($"Sweep {sweep.Folder.RunId} written to {sweep.Folder.Path}");
        output.WriteLine(FormattableString.Invariant(
            $"{totals.Passed} passed, {totals.Failed} failed, {totals.Errored} of them broke."));
        foreach (var world in page)
        {
            output.WriteLine(SaidOf(world));
        }

        if (totals.Worlds > page.Count)
        {
            output.WriteLine(FormattableString.Invariant(
                $"{page.Count} of {totals.Worlds} worlds listed, from {line.Skipped + 1}. Ask for the next page with --skip {line.Skipped + page.Count}."));
        }
    }

    private static string SaidOf(SweptWorld world)
    {
        var said = FormattableString.Invariant(
            $"Seed {world.Seed}: {(world.Pass ? "pass" : "fail")}, hash {HashOf(world)}, {world.FailedAssertions} claims did not hold, {world.BrokenRules} rules broke");
        if (world.Broken is { } broken)
        {
            said = FormattableString.Invariant(
                $"{said}. Rule '{broken.Invariant}' of module '{broken.Module}' broke on tick {broken.Tick}: {broken.Message}");
        }

        if (world.Bundle is { } bundle)
        {
            said = FormattableString.Invariant($"{said}. Bundled as {bundle}");
        }

        return world.Error is { } error
            ? FormattableString.Invariant(
                $"{said}. Engine error at tick {error.Tick} in system '{error.System}' of module '{error.Module}': {error.Message}")
            : said;
    }

    private static string HashOf(SweptWorld world) => world.FinalHash ?? "none";

    // An engine error in any world is the heavier answer, as it is for one run, and a claim that did not
    // hold is next (design section 9).
    private static int TheCodeEarnedBy(SweepTotals totals) => totals.Errored > 0
        ? ExitCode.EngineError
        : totals.Failed > 0 ? ExitCode.ScenarioFailed : ExitCode.Ok;

    private static bool TheCommandLine(string[] options, out SweepCommandLine line)
    {
        var shared = new RunOptions();
        var seeds = default(SeedRange);
        var named = false;
        var skipped = 0;
        var rest = options.AsSpan();
        line = new SweepCommandLine(shared, seeds, skipped);
        while (rest.Length > 0)
        {
            switch (rest)
            {
                case ["--seeds", var range, ..] when SeedRange.TryParse(range, out seeds):
                    named = true;
                    rest = rest[2..];
                    break;
                case ["--skip", var count, ..] when ACount(count, out skipped):
                    rest = rest[2..];
                    break;
                default:
                    var took = shared.Take(rest);
                    if (took == 0)
                    {
                        return false;
                    }

                    rest = rest[took..];
                    break;
            }
        }

        line = new SweepCommandLine(shared, seeds, skipped);
        return named && shared.Scenario.Length > 0;
    }

    // How many worlds to pass over before the page that is printed: none of them by default, and never a
    // negative number of them.
    private static bool ACount(string text, out int count) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count);

    /// <summary>
    /// What the verb was told: the options it shares with <c>econ run</c>, the seeds to sweep, and how many
    /// worlds to pass over before the page it prints.
    /// </summary>
    private sealed record SweepCommandLine(RunOptions Options, SeedRange Seeds, int Skipped);
}
