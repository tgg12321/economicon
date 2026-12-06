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

    private static int Bench(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, Func<BenchmarkHost> host,
        ReadOnlySpan<BenchmarkScenario> scenarios)
    {
        switch (options)
        {
            case [var suite]:
                return RunSuite(suite, DefaultBaselineFile, output, error, time, host, scenarios);
            case [var suite, "--baselines", var file]:
                return RunSuite(suite, file, output, error, time, host, scenarios);
            default:
                error.WriteLine(
                    $"Usage: econ bench <suite> [--baselines <file>]. Got: econ bench {string.Join(' ', options)}");
                return UsageError;
        }
    }

    // Nothing is measured and no file is touched until the command line, the suite and the host all hold up.
    private static int RunSuite(
        string suite, string baselineFile, TextWriter output, TextWriter error, TimeProvider time,
        Func<BenchmarkHost> readHost, ReadOnlySpan<BenchmarkScenario> scenarios)
    {
        var ofTheSuite = ScenariosOfTheSuite(suite, scenarios);
        if (ofTheSuite.Count == 0)
        {
            error.WriteLine($"Unknown suite '{suite}'. Suites: {SuiteNames(scenarios)}");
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

        BaselineFile baselines;
        try
        {
            baselines = BaselineFile.ReadFrom(baselineFile);
        }
        catch (InvalidOperationException cannotRead)
        {
            return CannotRead(error, cannotRead);
        }

        return MeasureSuite(suite, baselineFile, baselines, host.Machine, ofTheSuite, output, time);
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
        string suite, string baselineFile, BaselineFile baselines, Machine machine,
        List<BenchmarkScenario> ofTheSuite, TextWriter output, TimeProvider time)
    {
        output.WriteLine($"econ bench {suite} on {machine}");
        output.WriteLine($"baselines: {Path.GetFullPath(baselineFile)}");
        output.WriteLine();

        var failed = 0;
        foreach (var scenario in ofTheSuite)
        {
            var judgement = ScenarioJudgement.Of(
                scenario, ScenarioMeasurement.Of(scenario, time), baselines.Of(machine, scenario.Name));
            Report(output, judgement);
            if (!judgement.Passes)
            {
                failed++;
            }
        }

        output.WriteLine();
        var scenarioOrScenarios = ofTheSuite.Count == 1 ? "scenario" : "scenarios";
        output.WriteLine(
            $"{ofTheSuite.Count} {scenarioOrScenarios}: {ofTheSuite.Count - failed} passed, {failed} failed.");
        return failed == 0 ? Ok : ScenarioFailed;
    }

    private static void Report(TextWriter output, ScenarioJudgement judgement)
    {
        var measured = judgement.Measurement;
        output.WriteLine(
            $"{(judgement.Passes ? "ok" : "FAILED"),-8}{judgement.Scenario}: median {measured.MedianNanoseconds} ns, "
            + $"99th percentile {measured.Percentile99Nanoseconds} ns, maximum {measured.MaximumNanoseconds} ns, "
            + $"hitches {measured.Hitches}, bytes {measured.AllocatedBytes}");
        foreach (var reason in judgement.Failures)
        {
            output.WriteLine(ReasonIndent + reason);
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
