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
    /// the real one is handed in. Until the mod loader exists (M6), it is also where a mod's code is handed in:
    /// <paramref name="mods"/> take part in the run of <c>diag</c>.
    /// </summary>
    public static int Run(
        string[] args, TextWriter output, TextWriter error, TimeProvider time, params ReadOnlySpan<DiagWorkload> mods)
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
            case ["diag", .. var options]:
                return Diag(options, output, error, time, mods);
            default:
                error.WriteLine($"Unknown command '{args[0]}'. Commands: diag, info");
                return UsageError;
        }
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
