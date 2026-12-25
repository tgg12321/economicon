// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ diag</c>: the engine's fixed diagnostics workload, run into a run folder holding its
/// log, its metrics and its trace. Modules the host handed in take part in every tick, which is how a mod's
/// code is looked at until the mod loader exists (M6).
/// </summary>
internal static class DiagCommand
{
    internal static int Run(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, ReadOnlySpan<IModule> mods)
    {
        var json = false;
        var runsFolder = Program.DefaultRunsFolder;
        string? reportsFolder = null;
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
                case ["--reports", var reports, ..]:
                    reportsFolder = reports;
                    rest = rest[2..];
                    break;
                case ["--runs", var folder, ..]:
                    runsFolder = folder;
                    rest = rest[2..];
                    break;
                case ["--threads", var count, ..] when Program.IsAThreadCount(count, out jobThreads):
                    rest = rest[2..];
                    break;
                default:
                    error.WriteLine($"Usage: {Verbs.Diag.Usage}. Got: econ diag {string.Join(' ', options)}");
                    return ExitCode.UsageError;
            }
        }

        // Installed once the command line holds up and before the world is built, as econ run installs it,
        // and only for a line that named a reports folder (TheCrashGuardOfTheRun).
        var ticks = new TheTickTheRunReached();
        using var guard = TheCrashGuardOfTheRun.InstalledFor(reportsFolder, time, ticks);
        var run = DiagRun.Write(runsFolder, time, jobThreads, mods);
        if (json)
        {
            output.WriteLine(JsonSerializer.Serialize(run, EconJsonContext.Default.DiagRun));
        }
        else
        {
            output.WriteLine($"Run {run.RunId} written to {Path.GetDirectoryName(run.Log)}");
            output.WriteLine(
                $"Files: {Path.GetFileName(run.Log)}, {Path.GetFileName(run.Metrics)}, {Path.GetFileName(run.Trace)}");
        }

        return ExitCode.Ok;
    }
}
