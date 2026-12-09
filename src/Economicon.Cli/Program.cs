// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>Headless entry point: runs, sweeps and inspects simulations without any renderer.</summary>
public static class Program
{
    private const string DefaultRunsFolder = "runs";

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
                return BenchCommand.OfTheEnginesSuite(options, output, error, time);
            case [] or ["info"]:
                output.WriteLine($"{EngineInfo.Name} (contract v{EngineInfo.ContractVersion})");
                output.WriteLine($"Runtime: {RuntimeInformation.FrameworkDescription}, {Environment.ProcessorCount} logical cores");
                output.WriteLine($"Job threads by default: {JobThreads.Default} (the logical cores less one, at least one)");
                return ExitCode.Ok;
            case ["info", "--json"]:
                output.WriteLine(JsonSerializer.Serialize(EngineDescription.OfThisBuild(), EconJsonContext.Default.EngineDescription));
                return ExitCode.Ok;
            case ["info", ..]:
                error.WriteLine($"Usage: econ info [--json]. Got: econ {string.Join(' ', args)}");
                return ExitCode.UsageError;
            case ["diag", .. var options]:
                return Diag(options, output, error, time, mods);
            default:
                error.WriteLine($"Unknown command '{args[0]}'. Commands: bench, diag, info");
                return ExitCode.UsageError;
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
            ? BenchCommand.Run(options, output, error, time, host, scenarios)
            : Run(args, output, error, time);

    private static int Diag(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, ReadOnlySpan<DiagWorkload> mods)
    {
        var json = false;
        var runsFolder = DefaultRunsFolder;
        var jobThreads = JobThreads.Default;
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
                case ["--threads", var count, ..] when IsAThreadCount(count, out jobThreads):
                    rest = rest[2..];
                    break;
                default:
                    error.WriteLine(
                        $"Usage: econ diag [--json] [--runs <folder>] [--threads <count>]. Got: econ diag {string.Join(' ', options)}");
                    return ExitCode.UsageError;
            }
        }

        var run = DiagRun.Write(runsFolder, time, jobThreads, mods);
        if (json)
        {
            output.WriteLine(JsonSerializer.Serialize(run, EconJsonContext.Default.DiagRun));
        }
        else
        {
            output.WriteLine($"Run {run.RunId} written to {Path.GetDirectoryName(run.Log)}");
            output.WriteLine($"Files: {Path.GetFileName(run.Log)}, {Path.GetFileName(run.Metrics)}, {Path.GetFileName(run.Trace)}");
        }

        return ExitCode.Ok;
    }

    // A job scheduler has at least the thread that calls it.
    private static bool IsAThreadCount(string text, out int count) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count) && count >= 1;
}
