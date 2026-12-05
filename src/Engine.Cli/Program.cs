// SPDX-License-Identifier: AGPL-3.0-only

using TradeGame.Engine.Core;
using TradeGame.Engine.WorldSim;

namespace TradeGame.Engine.Cli;

/// <summary>Headless entry point: runs, sweeps and inspects simulations without any renderer.</summary>
public static class Program
{
    public static int Main(string[] args)
    {
        var command = args.Length > 0 ? args[0] : "info";
        switch (command)
        {
            case "info":
                Console.WriteLine($"{EngineInfo.Name} (contract v{EngineInfo.ContractVersion})");
                Console.WriteLine(WorldSimInfo.Description);
                Console.WriteLine($"Runtime: {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}, "
                    + $"{Environment.ProcessorCount} logical cores");
                return 0;
            default:
                Console.Error.WriteLine($"Unknown command '{command}'. Commands: info");
                return 2;
        }
    }
}
