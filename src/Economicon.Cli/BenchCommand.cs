// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ bench &lt;suite&gt;</c>: one pass over the scenarios of one suite, each measured, judged
/// against the baseline stored for this machine, and reported. <see cref="Program"/> dispatches to it.
/// </summary>
internal static class BenchCommand
{
    // Said in the usage and again in the report, from here, so the two cannot drift apart: without --against
    // the stored baseline is information and a difference from it fails nothing (goal.md, *Done when*,
    // item 4). Without this line a reader would take the difference the report prints for a verdict, which is
    // what it was until this goal.
    private const string TheBaselineIsInformation =
        "the stored baseline is information: a difference from it does not fail the run, and "
        + "--against <commit> is how a slowdown is judged.";

    // The suite first, then the options, as the usage line says: a word starting with '-' in the suite's place
    // is a mistyped option and not a suite nothing belongs to.
    internal static int Run(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, Func<BenchmarkHost> host,
        ReadOnlySpan<BenchmarkScenario> scenarios)
    {
        if (options is not [var suite, .. var afterTheSuite] || suite.StartsWith('-'))
        {
            return Usage(error, options);
        }

        if (BenchOptions.Of(suite, afterTheSuite) is not { } asked)
        {
            return Usage(error, options);
        }

        // --against judges this build against another build of the code in builds of its own and reads no
        // stored baseline at all (questions.md, A2), so an option about a stored baseline or about what a
        // pass in this process leaves behind is a mistake here rather than something quietly ignored.
        if (asked.Against is { } commitish && SaysNothingAgainstACommit(asked) is { } pointless)
        {
            error.WriteLine(
                $"econ bench --against {commitish} judges this build against that commit in runs of its own "
                + $"and reads no stored baseline, so '{pointless}' says nothing in this mode. "
                + "Nothing was measured.");
            return ExitCode.UsageError;
        }

        return RunSuite(
            asked,
            output,
            error,
            time,
            host,
            scenarios);
    }

    // The option asked for that says nothing when --against does the judging, or none when every option
    // asked for still means something.
    private static string? SaysNothingAgainstACommit(BenchOptions asked) => asked switch
    {
        { Record: true } => "--record",
        { TheDefaultBaselineFile: false } => "--baselines",
        { Pictures: not null } => "--pictures",
        _ => null,
    };

    // Said the same way wherever it is found: by the verb, when nothing handed in belongs to the suite, and
    // before a suite is made, when neither of the engine's own two was named (BenchSuites).
    internal static int UnknownSuite(TextWriter error, string suite, string suites)
    {
        error.WriteLine($"Unknown suite '{suite}'. Suites: {suites}");
        return ExitCode.UsageError;
    }

    private static int Usage(TextWriter error, string[] options)
    {
        error.WriteLine(
            $"Usage: econ bench <suite> [--json] [--record] [--baselines <file>] [--against <commit>] "
            + "[--pictures <folder>] [--only <scenario>] (repeatable). "
            + "Got: econ bench "
            + string.Join(' ', options));

        // --against is the one option of this verb whose meaning a reader cannot guess from its name: it
        // builds other code and changes what the verb judges by, so the usage says what it does.
        error.WriteLine(
            "--against <commit> builds that commit and judges this build against it over pairs of runs; this "
            + "build's own runs are still held to the zero-byte rule, and their times are reported against "
            + "each scenario's budget without failing the run.");
        error.WriteLine(TheBaselineIsInformation);
        return ExitCode.UsageError;
    }

    // Nothing is measured and no file is touched until the command line, the suite and the host all hold up.
    private static int RunSuite(
        BenchOptions options, TextWriter output, TextWriter error, TimeProvider time,
        Func<BenchmarkHost> readHost, ReadOnlySpan<BenchmarkScenario> scenarios)
    {
        var ofTheSuite = ScenariosOfTheSuite(options.Suite, scenarios);
        if (ofTheSuite.Count == 0)
        {
            return UnknownSuite(error, options.Suite, SuiteNames(scenarios));
        }

        if (SelectedScenarios(options.Only, ofTheSuite, error) is not { } selected)
        {
            return ExitCode.UsageError;
        }

        // The host and the baselines are read only once the command line and the suite hold up, so a usage
        // error is reported as one even on a machine the verb could not have measured on.
        BenchmarkHost host;
        try
        {
            host = readHost();
        }
        catch (InvalidOperationException cannotRead)
        {
            return AnEngineError(error, cannotRead.Message);
        }

        // A tick of code the JIT did not optimise is not the tick a game runs, so nothing is measured on such
        // a build (work/m1-measurement/progress.md, T7).
        if (host.UnoptimisedAssembly is { } unoptimised)
        {
            error.WriteLine(
                $"{unoptimised} was built without optimization, so a measured tick would not be the tick a "
                + "game runs. Build with -c Release. Nothing was measured.");
            return ExitCode.UsageError;
        }

        return RunOnTheHost(options, host, selected, output, error, time);
    }

    private static int RunOnTheHost(
        BenchOptions options, BenchmarkHost host, List<BenchmarkScenario> selected, TextWriter output,
        TextWriter error, TimeProvider time)
    {
        // Against another build, nothing is measured in this process: both builds measure the suite in
        // processes of their own, and this machine's stored baseline takes no part in it (questions.md, A2).
        if (options.Against is { } commitish)
        {
            var comparison = BenchComparison.Against(
                commitish, options.Suite, host.Machine, host.AllowedProcessors, selected)
                with
            { Only = options.Only };
            return comparison.Run(output, error, options.Json);
        }

        return MeasureOnTheHost(options, host, selected, output, error, time);
    }

    // The baselines of this machine, and what recording asks of them, are read before anything is measured:
    // a file that cannot be read, or a suite with nothing left to record, stops the run before its first tick.
    private static int MeasureOnTheHost(
        BenchOptions options, BenchmarkHost host, List<BenchmarkScenario> ofTheSuite, TextWriter output,
        TextWriter error, TimeProvider time)
    {
        BaselineFile baselines;
        BaselineRecording? recording = null;
        try
        {
            // The path is made absolute here and nowhere else: every message, the report and both files name
            // the one path, and a path the operating system cannot make sense of is an engine error before
            // anything is measured.
            options = options with { BaselineFilePath = BaselineFiles.FullPathOf(options.BaselineFilePath) };
            baselines = BaselineFile.ReadFrom(options.BaselineFilePath);

            // The same for the pictures' folder, which is made here too: a pass that cannot keep its
            // pictures is not spent first.
            if (options.Pictures is { } asked)
            {
                options = options with { Pictures = PictureFiles.Folder(asked) };
            }

            // Recording needs somewhere to record: a suite whose every scenario already has a baseline here
            // has nothing to ask for, and a stored baseline is never written over (goal.md, *Decisions
            // already made*).
            if (options.Record)
            {
                if (BaselinesOfEveryScenario(baselines, host.Machine, ofTheSuite) is { } alreadyStored)
                {
                    error.WriteLine(
                        $"Every scenario of '{options.Suite}' already has a baseline for {host.Machine}: "
                        + $"{alreadyStored}. A stored baseline is never written over: remove the entry from "
                        + $"'{options.BaselineFilePath}' and record it again. Nothing was measured.");
                    return ExitCode.UsageError;
                }

                recording = BaselineRecording.ReadFrom(baselines, options.BaselineFilePath);
            }
        }
        catch (InvalidOperationException cannotRead)
        {
            return AnEngineError(error, cannotRead.Message);
        }

        return MeasureSuite(options, baselines, recording, host, ofTheSuite, output, error, time);
    }

    // The scenarios of the suite, named in one line, when every one of them has a baseline for this machine;
    // none when at least one has not.
    private static string? BaselinesOfEveryScenario(
        BaselineFile baselines, Machine machine, List<BenchmarkScenario> ofTheSuite)
    {
        var stored = new List<string>(ofTheSuite.Count);
        foreach (var scenario in ofTheSuite)
        {
            if (baselines.Of(machine, scenario.Name) is null)
            {
                return null;
            }

            stored.Add(scenario.Name);
        }

        return string.Join(", ", stored);
    }

    // What could not be read or written, and where, is already the whole of what an engine error has to say:
    // every message handed in here names both (Machine.Of, BaselineFiles, WhatTheScenarioThrew).
    private static int AnEngineError(TextWriter error, string message)
    {
        error.WriteLine(message);
        return ExitCode.EngineError;
    }

    // What it threw is named and what it said is carried whole, so nothing of it is lost on the way out.
    private static string WhatTheScenarioThrew(BenchmarkScenario scenario, Exception threw) =>
        $"Scenario '{scenario.Name}' threw {threw.GetType().Name}: '{threw.Message}'. Nothing was measured "
        + "for it.";

    // One econ bench is one new process and one pass over the suite, its scenarios in the order they were
    // handed in, each made new for its pass (work/m1-measurement/questions.md, A8).
    private static int MeasureSuite(
        BenchOptions options, BaselineFile baselines, BaselineRecording? recording, BenchmarkHost host,
        List<BenchmarkScenario> ofTheSuite, TextWriter output, TextWriter error, TimeProvider time)
    {
        // The text report is written as the pass goes, so a long suite says what it has already done. One JSON
        // object cannot begin before the last scenario has run, so --json writes the text nowhere and prints
        // the object at the end: standard output then holds exactly one object, and nothing else.
        var text = options.Json ? TextWriter.Null : output;
        ReportWhereItRan(text, options, host);

        var scenarios = new List<ScenarioReport>(ofTheSuite.Count);
        var measured = new Dictionary<string, ScenarioMeasurement>(ofTheSuite.Count, StringComparer.Ordinal);
        foreach (var scenario in ofTheSuite)
        {
            if (Measured(scenario, time, error) is not { } measurement
                || !ScenarioPictures.Written(scenario, options.Pictures, error))
            {
                return ExitCode.EngineError;
            }

            var judgement = JudgementOf(
                scenario, measurement, baselines.Of(host.Machine, scenario.Name), measured);

            RecordedRun? recorded = null;
            string? picture;
            try
            {
                // Only a run that is within its own budget and allocated nothing may become a baseline: a
                // bad run stored as one would make every good run after it look like a regression.
                recorded = recording is not null && judgement.OnlyTheBaselineIsMissing
                    ? recording.Store(host.Machine, scenario.Name, judgement.Measurement)
                    : null;

                // Saved after the pass, as everything else the pass left is read, so nothing it costs is
                // measured; a scenario that draws nothing saves none.
                picture = options.Pictures is { } folder ? PictureFiles.SavedBy(scenario, folder) : null;
            }
            catch (InvalidOperationException cannotWrite)
            {
                // Both files were checked before the first tick, so only something that happened since can
                // bring us here. What the scenario measured is printed before the error all the same: it cost
                // the whole pass and nothing is left of it otherwise.
                PassLeft.Of(scenario, judgement, recorded, time).WriteTo(text, recorded is not null);
                return AnEngineError(error, cannotWrite.Message);
            }

            var reported = PassLeft.Of(scenario, judgement, recorded, time) with { Picture = picture };
            scenarios.Add(reported);
            reported.WriteTo(text, recording is not null);
        }

        return ReportTheSuite(options, host, scenarios, output, text);
    }

    // A scenario that limits its median to a share of another's, or allows it to add a share of another's,
    // is read against what that one measured earlier in this pass, on this machine and under this load: the
    // dictionary holds every scenario of the pass so far by name, and this one is added to it.
    private static ScenarioJudgement JudgementOf(
        BenchmarkScenario scenario, ScenarioMeasurement measurement, ScenarioBaseline? baseline,
        Dictionary<string, ScenarioMeasurement> measured)
    {
        var judgement = ScenarioJudgement.Of(
            scenario,
            measurement,
            baseline,
            scenario.MedianLimit is { } limit ? measured.GetValueOrDefault(limit.OfScenario) : null,
            scenario.AddedCostLimit is { } allowance ? measured.GetValueOrDefault(allowance.OfScenario) : null);

        // The first of a name, should a suite hold it twice: what a limit is read against is then the one a
        // reader finds first in the report.
        measured.TryAdd(scenario.Name, measurement);
        return judgement;
    }

    // One scenario's pass, or none when it threw: a scenario is a mod's code or a game's and may throw
    // anything, so anything is caught here and nowhere deeper - this pass is the verb's own boundary
    // (.claude/rules/code-quality.md).
    private static ScenarioMeasurement? Measured(BenchmarkScenario scenario, TimeProvider time, TextWriter error)
    {
        try
        {
            return ScenarioMeasurement.Of(scenario, time);
        }
        catch (Exception threw)
        {
            error.WriteLine(WhatTheScenarioThrew(scenario, threw));
            return null;
        }
    }

    // The last lines of a pass that got all the way through: how many of the suite's scenarios passed, and
    // with --json the one object that is then the whole of standard output.
    private static int ReportTheSuite(
        BenchOptions options, BenchmarkHost host, List<ScenarioReport> scenarios, TextWriter output,
        TextWriter text)
    {
        var report = BenchReport.Of(
            options.Suite, host.Machine, host.AllowedProcessors, options.BaselineFilePath, scenarios);
        text.WriteLine();
        var scenarioOrScenarios = scenarios.Count == 1 ? "scenario" : "scenarios";
        text.WriteLine(
            $"{scenarios.Count} {scenarioOrScenarios}: {report.Passed} passed, {report.Failed} failed.");

        if (options.Json)
        {
            output.WriteLine(JsonSerializer.Serialize(report, EconJsonContext.Default.BenchReport));
        }

        return report.Failed == 0 ? ExitCode.Ok : ExitCode.ScenarioFailed;
    }

    // The machine the numbers below it were measured on, and the file they were judged against. The default
    // is read under the folder econ was run in, so the line says so: a reader told only that a baseline is
    // missing would not know that running econ somewhere else is why (work/m1-measurement/progress.md, T22).
    private static void ReportWhereItRan(TextWriter text, BenchOptions options, BenchmarkHost host)
    {
        text.WriteLine($"econ bench {options.Suite} on {host.Machine}");

        // Beside the machine, because it is a fact about this run and not about the machine a baseline is
        // stored under: the agent job confines a run to half this PC's processors, and which half is what
        // tells two sixteen-processor runs apart (work/bench-ab/progress.md, T9).
        text.WriteLine($"processors this run may use: {host.AllowedProcessors}");
        text.WriteLine(options.TheDefaultBaselineFile
            ? $"baselines: {options.BaselineFilePath} (the default, '{BenchOptions.DefaultBaselineFile}' under "
                + "the folder econ was run in)"
            : $"baselines: {options.BaselineFilePath}");
        text.WriteLine(TheBaselineIsInformation);
        if (options.Pictures is { } pictures)
        {
            text.WriteLine($"pictures: {pictures}");
        }

        text.WriteLine();
    }

    private static List<BenchmarkScenario> ScenariosOfTheSuite(string suite, ReadOnlySpan<BenchmarkScenario> scenarios)
    {
        var ofTheSuite = new List<BenchmarkScenario>();
        foreach (var scenario in scenarios)
        {
            if (string.Equals(SuiteOf(scenario), suite, StringComparison.Ordinal))
            {
                ofTheSuite.Add(scenario);
            }
        }

        return ofTheSuite;
    }

    // Validate every name before reading the host or measuring: a typo must never turn into an empty pass.
    private static List<BenchmarkScenario>? SelectedScenarios(
        string[] only, List<BenchmarkScenario> ofTheSuite, TextWriter error)
    {
        if (only.Length == 0)
        {
            return ofTheSuite;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var scenario in ofTheSuite)
        {
            names.Add(scenario.Name);
        }

        foreach (var name in only)
        {
            if (!names.Contains(name))
            {
                var available = string.Join(", ", ofTheSuite.ConvertAll(scenario => scenario.Name));
                error.WriteLine($"Unknown scenario '{name}'. Scenarios: {available}");
                return null;
            }
        }

        // Preserve suite order and measure repeated selections once, so reports keep unique scenario names.
        var selected = new List<BenchmarkScenario>();
        var requested = new HashSet<string>(only, StringComparer.Ordinal);
        foreach (var scenario in ofTheSuite)
        {
            if (requested.Contains(scenario.Name))
            {
                selected.Add(scenario);
            }
        }

        return selected;
    }

    // A suite is a pack: the part of a scenario's pack:name before the colon, which BenchmarkScenario has
    // already checked is there.
    private static string SuiteOf(BenchmarkScenario scenario) => scenario.Name[..scenario.Name.IndexOf(':')];

    private static string SuiteNames(ReadOnlySpan<BenchmarkScenario> scenarios)
    {
        var suites = new List<string>();
        foreach (var scenario in scenarios)
        {
            var suite = SuiteOf(scenario);
            if (!suites.Contains(suite, StringComparer.Ordinal))
            {
                suites.Add(suite);
            }
        }

        return suites.Count == 0 ? "none" : string.Join(", ", suites);
    }
}
