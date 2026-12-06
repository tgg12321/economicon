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
    private const int UsageError = 2;

    private const string DefaultRunsFolder = "runs";

    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    /// <summary>Runs one command line, writing to the given streams, and returns its exit code.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error) =>
        Run(args, output, error, TimeProvider.System);

    /// <summary>
    /// Runs one command line with the given clock. The engine reads no clock itself; this program is where
    /// the real one is handed in.
    /// </summary>
    public static int Run(string[] args, TextWriter output, TextWriter error, TimeProvider time)
    {
        switch (args)
        {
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
            case ["diag"]:
                WriteDiagText(DiagRun.Write(DefaultRunsFolder, time), output);
                return Ok;
            case ["diag", "--runs", var runsFolder]:
                WriteDiagText(DiagRun.Write(runsFolder, time), output);
                return Ok;
            case ["diag", "--json"]:
                WriteDiagJson(DiagRun.Write(DefaultRunsFolder, time), output);
                return Ok;
            case ["diag", "--json", "--runs", var runsFolder]:
                WriteDiagJson(DiagRun.Write(runsFolder, time), output);
                return Ok;
            case ["diag", ..]:
                error.WriteLine($"Usage: econ diag [--json] [--runs <folder>]. Got: econ {string.Join(' ', args)}");
                return UsageError;
            default:
                error.WriteLine($"Unknown command '{args[0]}'. Commands: diag, info");
                return UsageError;
        }
    }

    private static void WriteDiagText(DiagRun run, TextWriter output)
    {
        output.WriteLine($"Run {run.RunId} written to {Path.GetDirectoryName(run.Log)}");
        output.WriteLine($"Files: {Path.GetFileName(run.Log)}, {Path.GetFileName(run.Metrics)}, {Path.GetFileName(run.Trace)}");
    }

    private static void WriteDiagJson(DiagRun run, TextWriter output) =>
        output.WriteLine(JsonSerializer.Serialize(run, EconJsonContext.Default.DiagRun));
}
