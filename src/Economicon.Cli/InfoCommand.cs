// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Text.Json;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ info</c>: which engine this binary is, which contract version it speaks and what it
/// would run on. It is also what the binary prints when it is given no verb at all.
/// </summary>
internal static class InfoCommand
{
    internal static int Run(string[] options, TextWriter output, TextWriter error)
    {
        switch (options)
        {
            case []:
                output.WriteLine($"{EngineInfo.Name} (contract v{EngineInfo.ContractVersion})");
                output.WriteLine(
                    $"Simulation version: {EngineInfo.SimulationVersion} (a recorded run plays back only on "
                    + "a build of this version)");
                output.WriteLine(
                    $"Runtime: {RuntimeInformation.FrameworkDescription}, {Environment.ProcessorCount} logical cores");
                output.WriteLine(
                    $"Job threads by default: {JobThreads.Default} (the logical cores less one, at least one)");
                return ExitCode.Ok;
            case ["--json"]:
                JsonAnswer.Write(
                    output,
                    JsonSerializer.Serialize(
                        EngineDescription.OfThisBuild(), EconJsonContext.Default.EngineDescription));
                return ExitCode.Ok;
            default:
                error.WriteLine($"Usage: {Verbs.Info.Usage}. Got: econ info {string.Join(' ', options)}");
                return ExitCode.UsageError;
        }
    }
}
