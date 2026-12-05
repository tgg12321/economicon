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

    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    /// <summary>Runs one command line, writing to the given streams, and returns its exit code.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error)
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
            default:
                error.WriteLine($"Unknown command '{args[0]}'. Commands: info");
                return UsageError;
        }
    }
}
