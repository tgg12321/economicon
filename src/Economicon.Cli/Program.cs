// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Text.Json;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>Headless entry point: runs, sweeps and inspects simulations without any renderer.</summary>
public static class Program
{
    // Exit codes, design section 9.
    private const int Ok = 0;
    private const int ScenarioFailed = 1;
    private const int UsageError = 2;
    private const int EngineError = 3;

    private const string DefaultRunsFolder = "runs";

    // As wide as the verdict a scenario's line starts with, so the reasons it failed sit under its name.
    private const string ReasonIndent = "        ";

    private static readonly string DefaultBaselineFile = Path.Combine("benchmarks", "baselines.jsonl");

    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    /// <summary>Runs one command line, writing to the given streams, and returns its exit code.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error) =>
        Run(args, output, error, TimeProvider.System);

    /// <summary>
    /// Runs one command line with the given clock. The engine reads no clock itself; this program is where
    /// the real one is handed in. Until the mod loader exists (M6), it is also where a mod's code is handed in:
    /// <paramref name="mods"/> take part in the run of <c>diag</c>.
    /// </summary>
    public static int Run(
        string[] args, TextWriter output, TextWriter error, TimeProvider time, params ReadOnlySpan<DiagWorkload> mods)
    {
        switch (args)
        {
            case ["bench", .. var options]:
                return BenchTheEnginesSuite(options, output, error, time);
            case [] or ["info"]:
                output.WriteLine($"{EngineInfo.Name} (contract v{EngineInfo.ContractVersion})");
                output.WriteLine($"Runtime: {RuntimeInformation.FrameworkDescription}, {Environment.ProcessorCount} logical cores");
                return Ok;
            case ["info", "--json"]:
                output.WriteLine(JsonSerializer.Serialize(EngineDescription.OfThisBuild(), EconJsonContext.Default.EngineDescription));
                return Ok;
            case ["info", ..]:
                error.WriteLine($"Usage: econ info [--json]. Got: econ {string.Join(' ', args)}");
                return UsageError;
            case ["diag", .. var options]:
                return Diag(options, output, error, time, mods);
            default:
                error.WriteLine($"Unknown command '{args[0]}'. Commands: bench, diag, info");
                return UsageError;
        }
    }

    /// <summary>
    /// Runs one command line with the given clock, a way to read the host a baseline is looked up under, and
    /// benchmark scenarios <c>bench</c> may run. Until the mod loader exists (M6), this is where a mod's
    /// scenario is handed in, as a mod's workload is handed to <c>diag</c>. Any other command runs as above.
    /// </summary>
    public static int Run(
        string[] args, TextWriter output, TextWriter error, TimeProvider time, Func<BenchmarkHost> host,
        params ReadOnlySpan<BenchmarkScenario> scenarios) =>
        args is ["bench", .. var options]
            ? Bench(options, output, error, time, host, scenarios)
            : Run(args, output, error, time);

    // The host is read for bench alone and not where the program starts, so econ info and econ diag still run
    // on a machine whose CPU model cannot be read (questions.md, A12). The suite is disposed after the pass:
    // it holds what the pass made.
    private static int BenchTheEnginesSuite(string[] options, TextWriter output, TextWriter error, TimeProvider time)
    {
        using var engine = new EngineSuite();
        return Bench(options, output, error, time, BenchmarkHost.OfThisProcess, engine.Scenarios());
    }

    // The suite first, then the options, as the usage line says: a word starting with '-' in the suite's place
    // is a mistyped option and not a suite nothing belongs to.
    private static int Bench(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, Func<BenchmarkHost> host,
        ReadOnlySpan<BenchmarkScenario> scenarios)
    {
        if (options is not [var suite, .. var afterTheSuite] || suite.StartsWith('-'))
        {
            return BenchUsage(error, options);
        }

        var json = false;
        var record = false;
        var baselineFile = DefaultBaselineFile;
        var rest = afterTheSuite.AsSpan();
        while (rest.Length > 0)
        {
            switch (rest)
            {
                case ["--json", ..]:
                    json = true;
                    rest = rest[1..];
                    break;
                case ["--record", ..]:
                    record = true;
                    rest = rest[1..];
                    break;
                case ["--baselines", var file, ..]:
                    baselineFile = file;
                    rest = rest[2..];
                    break;
                default:
                    return BenchUsage(error, options);
            }
        }

        return RunSuite(new BenchOptions(suite, baselineFile, json, record), output, error, time, host, scenarios);
    }

    private static int BenchUsage(TextWriter error, string[] options)
    {
        error.WriteLine(
            $"Usage: econ bench <suite> [--json] [--record] [--baselines <file>]. Got: econ bench "
            + string.Join(' ', options));
        return UsageError;
    }

    // Nothing is measured and no file is touched until the command line, the suite and the host all hold up.
    private static int RunSuite(
        BenchOptions options, TextWriter output, TextWriter error, TimeProvider time,
        Func<BenchmarkHost> readHost, ReadOnlySpan<BenchmarkScenario> scenarios)
    {
        var ofTheSuite = ScenariosOfTheSuite(options.Suite, scenarios);
        if (ofTheSuite.Count == 0)
        {
            error.WriteLine($"Unknown suite '{options.Suite}'. Suites: {SuiteNames(scenarios)}");
            return UsageError;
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
            return CannotRead(error, cannotRead);
        }

        // A tick of code the JIT did not optimise is not the tick a game runs, so nothing is measured on such
        // a build (work/m1-measurement/progress.md, T7).
        if (host.UnoptimisedAssembly is { } unoptimised)
        {
            error.WriteLine(
                $"{unoptimised} was built without optimization, so a measured tick would not be the tick a "
                + "game runs. Build with -c Release. Nothing was measured.");
            return UsageError;
        }

        return MeasureOnTheHost(options, host.Machine, ofTheSuite, output, error, time);
    }

    // The baselines of this machine, and what recording asks of them, are read before anything is measured:
    // a file that cannot be read, or a suite with nothing left to record, stops the run before its first tick.
    private static int MeasureOnTheHost(
        BenchOptions options, Machine machine, List<BenchmarkScenario> ofTheSuite, TextWriter output,
        TextWriter error, TimeProvider time)
    {
        BaselineFile baselines;
        BaselineRecording? recording = null;
        try
        {
            baselines = BaselineFile.ReadFrom(options.BaselineFilePath);

            // Recording needs somewhere to record: a suite whose every scenario already has a baseline here
            // has nothing to ask for, and a stored baseline is never written over (goal.md, *Decisions
            // already made*).
            if (options.Record)
            {
                if (BaselinesOfEveryScenario(baselines, machine, ofTheSuite) is { } alreadyStored)
                {
                    error.WriteLine(
                        $"Every scenario of '{options.Suite}' already has a baseline for {machine}: "
                        + $"{alreadyStored}. A stored baseline is never written over: remove the entry from "
                        + $"'{Path.GetFullPath(options.BaselineFilePath)}' and record it again. Nothing was measured.");
                    return UsageError;
                }

                recording = BaselineRecording.ReadFrom(baselines, options.BaselineFilePath);
            }
        }
        catch (InvalidOperationException cannotRead)
        {
            return CannotRead(error, cannotRead);
        }

        return MeasureSuite(options, baselines, recording, machine, ofTheSuite, output, time);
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

    // Both reads name what they could not read and where (Machine.Of, BaselineFile.ReadFrom), so the message
    // they raise is the whole of what an engine error has to say.
    private static int CannotRead(TextWriter error, InvalidOperationException cannotRead)
    {
        error.WriteLine(cannotRead.Message);
        return EngineError;
    }

    // One econ bench is one new process and one pass over the suite, its scenarios in the order they were
    // handed in, each made new for its pass (work/m1-measurement/questions.md, A8).
    private static int MeasureSuite(
        BenchOptions options, BaselineFile baselines, BaselineRecording? recording, Machine machine,
        List<BenchmarkScenario> ofTheSuite, TextWriter output, TimeProvider time)
    {
        // The text report is written as the pass goes, so a long suite says what it has already done. One JSON
        // object cannot begin before the last scenario has run, so --json writes the text nowhere and prints
        // the object at the end: standard output then holds exactly one object, and nothing else.
        var text = options.Json ? TextWriter.Null : output;
        var baselineFile = Path.GetFullPath(options.BaselineFilePath);
        text.WriteLine($"econ bench {options.Suite} on {machine}");
        text.WriteLine($"baselines: {baselineFile}");
        text.WriteLine();

        var scenarios = new List<ScenarioReport>(ofTheSuite.Count);
        foreach (var scenario in ofTheSuite)
        {
            var judgement = ScenarioJudgement.Of(
                scenario, ScenarioMeasurement.Of(scenario, time), baselines.Of(machine, scenario.Name));

            // Only a run that is within its own budget and allocated nothing may become a baseline: a bad run
            // stored as one would make every good run after it look like a regression.
            var recorded = recording is not null && judgement.OnlyTheBaselineIsMissing
                ? recording.Store(machine, scenario.Name, judgement.Measurement)
                : null;
            scenarios.Add(ScenarioReport.Of(judgement, recorded));
            Report(text, judgement, recorded, recording is not null);
        }

        var report = BenchReport.Of(options.Suite, machine, baselineFile, scenarios);
        text.WriteLine();
        var scenarioOrScenarios = ofTheSuite.Count == 1 ? "scenario" : "scenarios";
        text.WriteLine(
            $"{ofTheSuite.Count} {scenarioOrScenarios}: {report.Passed} passed, {report.Failed} failed.");

        if (options.Json)
        {
            output.WriteLine(JsonSerializer.Serialize(report, EconJsonContext.Default.BenchReport));
        }

        return report.Failed == 0 ? Ok : ScenarioFailed;
    }

    private static void Report(
        TextWriter output, ScenarioJudgement judgement, RecordedRun? recorded, bool recording)
    {
        var measured = judgement.Measurement;
        output.WriteLine(
            $"{(judgement.Passes ? "ok" : "FAILED"),-8}{judgement.Scenario}: median {measured.MedianNanoseconds} ns, "
            + $"99th percentile {measured.Percentile99Nanoseconds} ns, maximum {measured.MaximumNanoseconds} ns, "
            + $"hitches {measured.Hitches}, bytes {measured.AllocatedBytes}");
        // A run that was recorded has one complaint, that this machine had no baseline for the scenario, and
        // the line below answers it: the advice to record it would be stale, and a run is never judged
        // against the baseline it recorded itself.
        if (recorded is null)
        {
            foreach (var reason in judgement.Failures)
            {
                output.WriteLine(ReasonIndent + reason);
            }
        }

        if (recorded is { Baseline: { } written })
        {
            output.WriteLine(
                $"{ReasonIndent}recorded the baseline of {judgement.Scenario} from {recorded.Run} runs: "
                + $"median {written.MedianNanoseconds} ns, 99th percentile {written.Percentile99Nanoseconds} ns, "
                + $"maximum {written.MaximumNanoseconds} ns. This run was not judged against it.");
        }
        else if (recorded is { } run)
        {
            output.WriteLine(
                $"{ReasonIndent}recorded run {run.Run} of {run.OfRuns} of the baseline of {judgement.Scenario}; "
                + "this run was not judged against a baseline. Run --record again on a quiet machine.");
        }
        else if (recording && judgement.Baseline is null)
        {
            output.WriteLine(
                $"{ReasonIndent}not recorded: {judgement.Scenario} must be within its own budget and allocate "
                + "nothing before a run of it may become its baseline.");
        }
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

    /// <summary>What one command line of <c>bench</c> asked for.</summary>
    private readonly record struct BenchOptions(string Suite, string BaselineFilePath, bool Json, bool Record);

    private static int Diag(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, ReadOnlySpan<DiagWorkload> mods)
    {
        var json = false;
        var runsFolder = DefaultRunsFolder;
        var rest = options.AsSpan();
        while (rest.Length > 0)
        {
            switch (rest)
            {
                case ["--json", ..]:
                    json = true;
                    rest = rest[1..];
                    break;
                case ["--runs", var folder, ..]:
                    runsFolder = folder;
                    rest = rest[2..];
                    break;
                default:
                    error.WriteLine($"Usage: econ diag [--json] [--runs <folder>]. Got: econ diag {string.Join(' ', options)}");
                    return UsageError;
            }
        }

        var run = DiagRun.Write(runsFolder, time, mods);
        if (json)
        {
            output.WriteLine(JsonSerializer.Serialize(run, EconJsonContext.Default.DiagRun));
        }
        else
        {
            output.WriteLine($"Run {run.RunId} written to {Path.GetDirectoryName(run.Log)}");
            output.WriteLine($"Files: {Path.GetFileName(run.Log)}, {Path.GetFileName(run.Metrics)}, {Path.GetFileName(run.Trace)}");
        }

        return Ok;
    }
}
