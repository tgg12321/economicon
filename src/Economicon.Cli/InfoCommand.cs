// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Text.Json;
using Economicon.Core;
using Economicon.Platform;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ info</c>: which engine this binary is, which contract version it speaks and what it
/// would run on. It is also what the binary prints when it is given no verb at all. With <c>--gpu</c> it
/// answers the other question about what it would run on: it creates a graphics device the way a game does,
/// with no window, and says which driver that took.
/// </summary>
internal static class InfoCommand
{
    internal static int Run(string[] options, TextWriter output, TextWriter error)
    {
        var json = false;
        var gpu = false;
        string? driver = null;
        var rest = options.AsSpan();
        while (rest.Length > 0)
        {
            switch (rest)
            {
                case ["--json", ..]:
                    json = true;
                    rest = rest[1..];
                    break;
                case ["--gpu", ..]:
                    gpu = true;
                    rest = rest[1..];
                    break;
                case ["--driver", var named, ..]:
                    driver = named;
                    rest = rest[2..];
                    break;
                default:
                    return Usage(options, error);
            }
        }

        // A driver named with nothing to ask it of would describe the build and report no driver at all,
        // which is the one way this line can be read wrong.
        if (driver is not null && !gpu)
        {
            return Usage(options, error);
        }

        return gpu ? TheGpuStart(driver, json, output, error) : ThisBuild(json, output);
    }

    private static int Usage(string[] options, TextWriter error)
    {
        error.WriteLine($"Usage: {Verbs.Info.Usage}. Got: econ info {string.Join(' ', options)}");
        return ExitCode.UsageError;
    }

    private static int ThisBuild(bool json, TextWriter output)
    {
        if (json)
        {
            JsonAnswer.Write(
                output,
                JsonSerializer.Serialize(
                    EngineDescription.OfThisBuild(), EconJsonContext.Default.EngineDescription));
            return ExitCode.Ok;
        }

        output.WriteLine($"{EngineInfo.Name} (contract v{EngineInfo.ContractVersion})");
        output.WriteLine(
            $"Simulation version: {EngineInfo.SimulationVersion} (a recorded run plays back only on "
            + "a build of this version)");
        output.WriteLine(
            $"Runtime: {RuntimeInformation.FrameworkDescription}, {Environment.ProcessorCount} logical cores");
        output.WriteLine(
            $"Job threads by default: {JobThreads.Default} (the logical cores less one, at least one)");
        return ExitCode.Ok;
    }

    // The device is created through the same public path a game's host takes, so what is reported is what a
    // game would get: a driver named here is the player's choice, which falls back to the rest.
    private static int TheGpuStart(string? chosenDriver, bool json, TextWriter output, TextWriter error)
    {
        GpuStartReport report;
        try
        {
            using var app = new App(chosenGpuDriver: chosenDriver);

            // An App that creates a GPU device always has both: only one created without a device has not.
            report = GpuStartReport.Of(app.GpuStart!, app.GpuDevice!, App.GpuDrivers);
        }
        catch (Exception noDevice) when (noDevice is PlatformException or DllNotFoundException)
        {
            error.WriteLine(noDevice.Message);
            return ExitCode.EngineError;
        }

        if (json)
        {
            JsonAnswer.Write(
                output, JsonSerializer.Serialize(report, EconJsonContext.Default.GpuStartReport));
        }
        else
        {
            output.WriteLine(report.AsText());
        }

        return ExitCode.Ok;
    }
}
