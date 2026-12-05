// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>Headless entry point: runs, sweeps and inspects simulations without any renderer.</summary>
public static class Program
{
    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    /// <summary>Runs one command line and returns its exit code (design section 9: 0 ok, 2 usage error).</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        var command = args.Length > 0 ? args[0] : "info";
        switch (command)
        {
            case "info" when args is [_, "--json"]:
                output.WriteLine(JsonSerializer.Serialize(EngineDescription.OfThisBuild(), EconJsonContext.Default.EngineDescription));
                return 0;
            case "info":
                output.WriteLine($"{EngineInfo.Name} (contract v{EngineInfo.ContractVersion})");
                output.WriteLine($"Runtime: {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}, "
                    + $"{Environment.ProcessorCount} logical cores");
                return 0;
            default:
                error.WriteLine($"Unknown command '{command}'. Commands: info");
                return 2;
        }
    }
}
