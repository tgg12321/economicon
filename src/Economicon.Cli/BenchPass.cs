// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// One pass of <c>econ bench &lt;suite&gt; --json</c> in a build's own process, and the median tick of every
/// scenario the report it printed named. A comparison measures two builds, so a pass cannot run in this
/// process: <see cref="Econ"/> is the other build's own (goal.md, outcome 1). What the child exits with is
/// read, never obeyed: a scenario of an older build failing its own budget or its own stored baseline is that
/// build's verdict on itself and not the comparison's (questions.md, A3).
/// </summary>
/// <param name="Econ">
/// The <c>econ.dll</c> of the build to measure, started through the <c>dotnet</c> on the path. Not the
/// launcher built beside it: that one looks for a globally installed runtime rather than for the <c>dotnet</c>
/// that built the assembly (work/bench-ab/progress.md, T4).
/// </param>
/// <param name="Suite">The suite to measure, as the verb's own first argument.</param>
/// <param name="Timeout">
/// How long one pass may take before the child is stopped and the comparison gives up on it. It has to cover
/// a cold start of the runtime and the whole suite: a pass of the <c>engine</c> suite measured about a second
/// on the owner's PC (work/bench-ab/progress.md, T3, 24 passes in 25 s), and the number is the caller's
/// because a mod's suite is as long as the mod made it.
/// </param>
public sealed record BenchPass(string Econ, string Suite, TimeSpan Timeout)
{
    private const string Muxer = "dotnet";

    /// <summary>
    /// How much of what the child printed a message about it carries, so nothing another build prints makes
    /// an unbounded message (.claude/rules/visibility.md).
    /// </summary>
    private const int MostCharactersQuoted = 2_000;

    /// <summary>
    /// Runs the pass and answers the median tick, in whole nanoseconds, of every scenario the build reported,
    /// under the scenario's <c>pack:name</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The build measured nothing a comparison can use: it did not start, did not end within
    /// <see cref="Timeout"/>, exited with neither 0 nor 1, or printed something that is not one report.
    /// </exception>
    public IReadOnlyDictionary<string, long> Measure()
    {
        var printed = WhatItPrinted();

        // 0 is a pass and 1 is a scenario failing its own check, which this comparison does not judge by.
        // Any other code is a build that never got as far as measuring (design section 9).
        return printed.ExitCode is ExitCode.Ok or ExitCode.ScenarioFailed
            ? MediansIn(printed)
            : throw MeasuredNothing(printed, $"it exited {printed.ExitCode}");
    }

    private Dictionary<string, long> MediansIn(PrintedByTheBuild printed)
    {
        // The report is the whole of standard output under --json, so the output is read as one object and
        // not searched for one: anything else there means this is not a report of this engine's econ.
        if (printed.StandardOutput.AsSpan().IsWhiteSpace())
        {
            throw MeasuredNothing(printed, "it printed no report on standard output");
        }

        BenchReport? report;
        try
        {
            report = JsonSerializer.Deserialize(printed.StandardOutput, EconJsonContext.Default.BenchReport);
        }
        catch (JsonException notAReport)
        {
            throw MeasuredNothing(printed, $"what it printed is not a report: {notAReport.Message}");
        }

        // A deserializer is not a validator: an object of some other shape, and the JSON null, both come back
        // without a complaint and with nothing in them. Those are the fields this pass reads, so this is
        // where they are read for being there, while the command line and the output are still to hand.
        if (report?.Scenarios is null)
        {
            throw MeasuredNothing(printed, "what it printed is not a report of this engine's econ: no scenarios");
        }

        var medians = new Dictionary<string, long>(report.Scenarios.Count, StringComparer.Ordinal);
        foreach (var scenario in report.Scenarios)
        {
            if (scenario is null || string.IsNullOrWhiteSpace(scenario.Scenario))
            {
                throw MeasuredNothing(printed, "it reported a scenario with no name");
            }

            // A scenario reported twice would leave the comparison judging one of two numbers and saying
            // nothing about the other, so it is the end of this pass rather than a number quietly dropped.
            if (!medians.TryAdd(scenario.Scenario, scenario.MedianNanoseconds))
            {
                throw MeasuredNothing(printed, $"it reported '{scenario.Scenario}' more than once");
            }
        }

        return medians;
    }

    private PrintedByTheBuild WhatItPrinted()
    {
        using var child = Process.Start(StartInfo())
            ?? throw new InvalidOperationException($"'{CommandLine}' started no process of its own.");

        // Both streams are read while the child runs: one that fills a pipe and waits for it to be drained
        // would never exit. Reading ends when the last process holding the output has gone, which can be
        // after the child itself, so one timeout covers the pass and its output.
        var standardOutput = child.StandardOutput.ReadToEndAsync();
        var standardError = child.StandardError.ReadToEndAsync();
        try
        {
            Task.WhenAll(child.WaitForExitAsync(), standardOutput, standardError)
                .WaitAsync(Timeout)
                .GetAwaiter()
                .GetResult();
        }
        catch (TimeoutException stuck)
        {
            Stop(child);
            throw new InvalidOperationException(
                $"The build at '{Econ}' did not finish its pass within {Timeout} and was stopped. "
                + $"Command: {CommandLine}.",
                stuck);
        }

        return new PrintedByTheBuild(child.ExitCode, standardOutput.Result, standardError.Result);
    }

    // On Windows everything the pass started goes with it, so nothing of a pass that was given up on keeps
    // measuring beside the next one. On Unix only the child: the runtime's tree kill sends SIGSTOP before
    // SIGKILL, and a stopped member of a process group that is then orphaned makes macOS signal SIGHUP and
    // SIGCONT to every process in that group - which econ's own shell and its ancestors are in, and which is
    // how the same call took CI's macOS job down (work/m0-build-guarantees/progress.md, *The macOS hang*).
    // A bench pass starts nothing itself, so there is nothing under it to miss (questions.md, A7).
    private static void Stop(Process child) => child.Kill(entireProcessTree: OperatingSystem.IsWindows());

    private ProcessStartInfo StartInfo()
    {
        var start = new ProcessStartInfo(Muxer)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in Arguments)
        {
            start.ArgumentList.Add(argument);
        }

        return start;
    }

    private string[] Arguments => [Econ, "bench", Suite, "--json"];

    // The whole line, so a reader can run the pass again by hand: that is most of what makes a build's
    // silence diagnosable at all.
    private string CommandLine => $"{Muxer} {string.Join(' ', Arguments)}";

    private InvalidOperationException MeasuredNothing(PrintedByTheBuild printed, string why) =>
        new($"The build at '{Econ}' measured nothing: {why}. Command: {CommandLine}. It printed on standard "
            + $"output {Quoted(printed.StandardOutput)} and on standard error {Quoted(printed.StandardError)}.");

    private static string Quoted(string printed) =>
        printed.Length <= MostCharactersQuoted
            ? $"'{printed}'"
            : $"'{printed[..MostCharactersQuoted]}' and {printed.Length - MostCharactersQuoted} characters more";

    /// <summary>What one finished pass left on each stream, and the code it exited with.</summary>
    private readonly record struct PrintedByTheBuild(int ExitCode, string StandardOutput, string StandardError);
}
