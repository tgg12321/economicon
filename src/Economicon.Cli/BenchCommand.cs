// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ bench &lt;suite&gt;</c>: one pass over the scenarios of one suite, each measured, judged
/// against the baseline stored for this machine, and reported. <see cref="Program"/> dispatches to it.
/// </summary>
internal static partial class BenchCommand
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
        ReadOnlySpan<BenchmarkScenario> scenarios, EconLaunch? childLaunch)
    {
        if (options is not [var suite, .. var afterTheSuite] || suite.StartsWith('-'))
        {
            return Usage(error, options);
        }

        if (BenchOptions.Of(suite, afterTheSuite) is not { } read)
        {
            return Usage(error, options);
        }

        var asked = read with { ChildLaunch = childLaunch };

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
            + "[--pictures <folder>] [--only <scenario>] (repeatable) [--hitch-over <microseconds>] "
            + "[--nightly] [--for-a-suite-run] "
            + "[--measured-earlier <scenario>=<median>,<99th>,<maximum>] (repeatable). "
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

        var inAChildOfItsOwn = HowAChildOfThisRunIsStarted(options, ofTheSuite);
        var scenarios = new List<ScenarioReport>(ofTheSuite.Count);
        var measured = WhatThePassHasMeasuredAlready(options, ofTheSuite.Count);

        foreach (var scenario in ofTheSuite)
        {
            // One child at a time and one scenario each, in the suite's order: what an earlier scenario left
            // in the runtime is then in no later scenario's numbers, and the parent keeps what the child said.
            if (inAChildOfItsOwn is { } launch)
            {
                var inAChild = MeasuredInAChild(
                    launch, options, scenario, baselines, host.Machine, recording is not null, measured);
                scenarios.Add(inAChild);
                inAChild.WriteTo(text, recording is not null);
                continue;
            }

            if (Measured(scenario, time, error, options.HitchOverMicroseconds, options.Nightly)
                    is not { } measurement
                || !ScenarioPictures.Written(scenario, options.Pictures, error))
            {
                return ExitCode.EngineError;
            }

            // The shape is read after the pass, where every other thing a scenario says about its pass is
            // read: a scene knows the backend it drew on only once its device exists (T8).
            var besideTheRest = BesideTheRestOf(options, ofTheSuite);
            var measuredUnder = ShapeOf(scenario, measurement, besideTheRest);
            var judgement = JudgementOf(
                scenario, measurement, baselines, host.Machine, measuredUnder, measured, options.Nightly);
            if (Reported(
                    scenario, judgement, measuredUnder, besideTheRest, options, recording, host, time, text,
                    error)
                is not { } reported)
            {
                return ExitCode.EngineError;
            }

            scenarios.Add(reported);
            reported.WriteTo(text, recording is not null);
        }

        return ReportTheSuite(options, host, scenarios, output, text);
    }

    // One scenario measured in a child of its own: under the options the run was started with, and under the
    // time limit of a pass of that one scenario rather than of the whole suite (PassTimeLimit).
    private static ScenarioReport MeasuredInAChild(
        EconLaunch launch, BenchOptions options, BenchmarkScenario scenario, BaselineFile baselines,
        Machine machine, bool recording, Dictionary<string, ScenarioMeasurement> measured)
    {
        var inAChild = new ScenarioPass(
            launch, options.Suite, scenario.Name, PassTimeLimit.OfAPassOf([scenario]))
        {
            Options = options.WhatAChildIsGiven(
                recording && NoBaselineIsStoredFor(
                    baselines, machine, scenario, besideTheRestOfItsSuite: false),
                WhatItsLimitsAreReadAgainst(scenario, measured)),
        }.Report();

        WhatTheChildMeasured(inAChild, measured);
        return inAChild;
    }

    // What the pass this run belongs to had measured before it: nothing in a run that measures its whole
    // suite, and what the parent handed over in a child, which measures one scenario and can measure no
    // other, so a limit that names another is read against the numbers the parent passes (T5).
    private static Dictionary<string, ScenarioMeasurement> WhatThePassHasMeasuredAlready(
        BenchOptions options, int scenarios)
    {
        var measured = new Dictionary<string, ScenarioMeasurement>(scenarios, StringComparer.Ordinal);
        foreach (var earlier in options.MeasuredEarlierInThePass)
        {
            measured[earlier.Scenario] = earlier.Measurement;
        }

        return measured;
    }

    // What the scenarios this one's limits name measured earlier in the pass, for the child to read them
    // against. A limit that names a scenario the pass has not run hands over nothing, and the child reports
    // no reading and fails the scenario, exactly as a pass in one process does (ScenarioJudgement).
    private static List<MeasuredEarlier> WhatItsLimitsAreReadAgainst(
        BenchmarkScenario scenario, Dictionary<string, ScenarioMeasurement> measured)
    {
        var named = new List<MeasuredEarlier>(2);
        foreach (var name in new[] { scenario.MedianLimit?.OfScenario, scenario.AddedCostLimit?.OfScenario })
        {
            if (name is not null
                && !named.Exists(earlier => string.Equals(earlier.Scenario, name, StringComparison.Ordinal))
                && measured.TryGetValue(name, out var itsPass))
            {
                named.Add(MeasuredEarlier.Of(name, itsPass));
            }
        }

        return named;
    }

    // What a child measured, kept as this pass's own record of it, so a scenario after it whose limit names
    // it is read against the numbers the report carries. A child that measured nothing says so by carrying no
    // process it was measured in, and has no numbers to keep (ScenarioPass, T4).
    private static void WhatTheChildMeasured(
        ScenarioReport row, Dictionary<string, ScenarioMeasurement> measured)
    {
        if (row.MeasuredIn is null)
        {
            return;
        }

        // The first of a name, should a suite hold it twice, as a pass in one process keeps it (JudgementOf).
        measured.TryAdd(
            row.Scenario,
            new ScenarioMeasurement(
                row.MedianNanoseconds,
                row.Percentile99Nanoseconds,
                row.MaximumNanoseconds,
                row.Hitches,
                row.AllocatedBytes));
    }

    // How a child that measures one scenario of this run is started, or none when this run measures its
    // scenarios in the process it was started in. A run that selects exactly one scenario is the run a child
    // itself is, so it measures here and a child never starts a child of its own.
    private static EconLaunch? HowAChildOfThisRunIsStarted(
        BenchOptions options, List<BenchmarkScenario> ofTheSuite) =>
        ofTheSuite.Count > 1 ? options.ChildLaunch : null;

    // What the pass leaves in the report, with whatever --record stored for it and whatever picture it saved,
    // or none when a file it had to write could not be written: both were checked before the first tick, so
    // only something that happened since can bring that about.
    private static ScenarioReport? Reported(
        BenchmarkScenario scenario, ScenarioJudgement judgement, string? measuredUnder,
        bool besideTheRestOfItsSuite, BenchOptions options, BaselineRecording? recording, BenchmarkHost host,
        TimeProvider time, TextWriter text, TextWriter error)
    {
        RecordedRun? recorded = null;
        try
        {
            // Only a run that is within its own budget and allocated nothing may become a baseline: a bad
            // run stored as one would make every good run after it look like a regression.
            recorded = recording is not null && judgement.OnlyTheBaselineIsMissing
                ? recording.Store(host.Machine, scenario.Name, judgement.Measurement, measuredUnder)
                : null;

            // Saved after the pass, as everything else the pass left is read, so nothing it costs is
            // measured; a scenario that draws nothing saves none.
            var picture = options.Pictures is { } folder ? PictureFiles.SavedBy(scenario, folder) : null;
            return PassLeft.Of(
                scenario, judgement, recorded, time, host.Machine, measuredUnder,
                besideTheRestOfItsSuite) with
            { Picture = picture };
        }
        catch (InvalidOperationException cannotWrite)
        {
            // What the scenario measured is printed before the error all the same: it cost the whole pass and
            // nothing is left of it otherwise.
            PassLeft.Of(
                    scenario, judgement, recorded, time, host.Machine, measuredUnder, besideTheRestOfItsSuite)
                .WriteTo(text, recorded is not null);
            AnEngineError(error, cannotWrite.Message);
            return null;
        }
    }

    // One scenario's pass, or none when it threw: a scenario is a mod's code or a game's and may throw
    // anything, so anything is caught here and nowhere deeper - this pass is the verb's own boundary
    // (.claude/rules/code-quality.md).
    private static ScenarioMeasurement? Measured(
        BenchmarkScenario scenario, TimeProvider time, TextWriter error, int? hitchOverMicroseconds,
        bool nightly)
    {
        try
        {
            return ScenarioMeasurement.Of(
                scenario,
                time,
                hitchOverMicroseconds is { } over ? TimeSpan.FromMicroseconds(over) : null,
                nightly);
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
            options.Suite,
            host.Machine,
            BenchBuild.OfThisProcess(),
            host.AllowedProcessors,
            options.BaselineFilePath,
            scenarios);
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
}
