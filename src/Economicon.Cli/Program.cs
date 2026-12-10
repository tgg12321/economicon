// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>Headless entry point: runs, sweeps and inspects simulations without any renderer.</summary>
public static class Program
{
    /// <summary>Where a verb writes its run folders unless it was given another one (<c>--runs</c>).</summary>
    internal const string DefaultRunsFolder = "runs";

    // What every line of output a machine compares ends with, whatever the platform's own newline is.
    private const char LineFeed = '\n';

    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    /// <summary>Runs one command line, writing to the given streams, and returns its exit code.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error) =>
        Run(args, output, error, TimeProvider.System);

    /// <summary>
    /// Runs one command line with the def types <c>content</c> is to check the packs' defs against. Until the
    /// mod loader exists (M6), this is where a sample pack's or a mod's def types are handed in, as a mod's
    /// module is handed to <c>diag</c> and its scenario to <c>bench</c>; without them nothing says what fields
    /// a def has, so the defs are reported as not checked rather than as a pack full of unknown types. Any
    /// other command runs as above.
    /// </summary>
    public static int Run(
        string[] args, TextWriter output, TextWriter error, DefTypeRegistry? defTypes) =>
        args is ["content", .. var options]
            ? ContentCommand.Run(options, output, error, defTypes)
            : Run(args, output, error, TimeProvider.System);

    /// <summary>
    /// Runs one command line with the given clock. The engine reads no clock itself; this program is where
    /// the real one is handed in. Until the mod loader exists (M6), it is also where a mod's code is handed in:
    /// <paramref name="mods"/> are modules of the world <c>diag</c> runs, in any order.
    /// </summary>
    public static int Run(
        string[] args, TextWriter output, TextWriter error, TimeProvider time, params ReadOnlySpan<IModule> mods) =>
        Run(args, output, error, time, ModuleCatalog.OfTheEngine, mods);

    /// <summary>
    /// Runs one command line with the given clock and the modules a scenario may name
    /// (<see cref="ModuleCatalog"/>). This is the one entry point every verb that runs a scenario goes
    /// through: the <c>econ</c> binary hands in the engine's own catalog, and a test hands in one that adds a
    /// mod's module or a module of its own, which is how a mod takes part until the mod loader exists (M6).
    /// </summary>
    public static int Run(
        string[] args, TextWriter output, TextWriter error, TimeProvider time, ModuleCatalog catalog) =>
        Run(args, output, error, time, catalog, mods: default);

    private static int Run(
        string[] args, TextWriter output, TextWriter error, TimeProvider time, ModuleCatalog catalog,
        ReadOnlySpan<IModule> mods)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(catalog);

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
                // The line ends with the one byte this program writes and not with the newline the writer or
                // the platform would choose: CI compares this output between Windows, Linux, macOS and the
                // native build byte for byte (work/m0-build-guarantees/summary.md).
                output.Write(JsonSerializer.Serialize(EngineDescription.OfThisBuild(), EconJsonContext.Default.EngineDescription));
                output.Write(LineFeed);
                return ExitCode.Ok;
            case ["info", ..]:
                error.WriteLine($"Usage: econ info [--json]. Got: econ {string.Join(' ', args)}");
                return ExitCode.UsageError;
            case ["content", .. var options]:
                return ContentCommand.Run(options, output, error);
            case ["diag", .. var options]:
                return Diag(options, output, error, time, mods);
            case ["run", .. var options]:
                return RunCommand.Run(options, output, error, time, catalog);
            case ["hash-trail", .. var options]:
                return HashTrailCommand.Run(options, output, error, default);
            case ["rules", .. var options]:
                return Rules(options, output, error);
            default:
                error.WriteLine(
                    $"Unknown command '{args[0]}'. Commands: bench, content, diag, hash-trail, info, rules, run");
                return ExitCode.UsageError;
        }
    }

    // What this build makes of the engine's generated sample rules. The NativeAOT check runs it on both
    // builds: the rules are compiled and evaluated by the binary that prints them.
    private static int Rules(string[] options, TextWriter output, TextWriter error)
    {
        switch (options)
        {
            case ["samples"]:
                output.WriteLine(RuleSamplesReport.OfEverySample().AsText());
                return ExitCode.Ok;
            case ["samples", "--json"]:
                // Ended with the one byte, as info --json is: a machine compares this line between builds.
                output.Write(JsonSerializer.Serialize(
                    RuleSamplesReport.OfEverySample(), EconJsonContext.Default.RuleSamplesReport));
                output.Write(LineFeed);
                return ExitCode.Ok;
            default:
                error.WriteLine(
                    $"Usage: econ rules samples [--json]. Got: econ rules{string.Concat(options.Select(option => $" {option}"))}");
                return ExitCode.UsageError;
        }
    }

    /// <summary>
    /// Runs one command line with the given clock, a way to read the host a baseline is looked up under, and
    /// benchmark scenarios <c>bench</c> may run. Until the mod loader exists (M6), this is where a mod's
    /// scenario is handed in, as a mod's module is handed to <c>diag</c>. Any other command runs as above.
    /// </summary>
    public static int Run(
        string[] args, TextWriter output, TextWriter error, TimeProvider time, Func<BenchmarkHost> host,
        params ReadOnlySpan<BenchmarkScenario> scenarios) =>
        args is ["bench", .. var options]
            ? BenchCommand.Run(options, output, error, time, host, scenarios)
            : Run(args, output, error, time);

    /// <summary>
    /// Runs one command line with hash trail sections a mod declared, which <c>hash-trail</c> writes after
    /// the engine's own. Until the mod loader exists (M6), this is where a mod's section is handed in, as a
    /// mod's scenario is handed to <c>bench</c>. Any other command runs as above.
    /// </summary>
    public static int Run(
        string[] args, TextWriter output, TextWriter error, params ReadOnlySpan<HashTrailSection> sections) =>
        args is ["hash-trail", .. var options]
            ? HashTrailCommand.Run(options, output, error, sections)
            : Run(args, output, error, TimeProvider.System);

    private static int Diag(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, ReadOnlySpan<IModule> mods)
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

    // A job scheduler has at least the thread that calls it. Shared with econ run, which takes the same
    // option: a verb that builds a world says how many threads its systems may split their work across.
    internal static bool IsAThreadCount(string text, out int count) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count) && count >= 1;
}
