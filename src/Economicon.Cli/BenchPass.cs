// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// One pass of <c>econ bench &lt;suite&gt; --json</c> in a build's own process, and the median tick of every
/// scenario the report it printed named. A comparison measures two builds, so a pass cannot run in this
/// process: <see cref="Econ"/> is the other build's own (goal.md, outcome 1). What the child exits with is
/// read, never obeyed: a scenario of an older build failing its own budget, or every scenario of either build
/// failing on the baseline no pass is given (<see cref="NoStoredBaseline"/>), is that build's verdict on
/// itself and not the comparison's (questions.md, A3).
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
    /// <summary>
    /// Runs the pass and answers what the build measured for every scenario it reported, under the
    /// scenario's <c>pack:name</c>. The median is what a pair is made of; the rest is what the zero-byte
    /// rule and the scenario's own time budgets are read against (<see cref="ScenarioComparison"/>).
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The build measured nothing a comparison can use: it did not start, did not end within
    /// <see cref="Timeout"/>, exited with neither 0 nor 1, or printed something that is not one report.
    /// </exception>
    public IReadOnlyDictionary<string, ScenarioMeasurement> Measure()
    {
        var printed = WhatItPrinted();

        // 0 is a pass and 1 is a scenario failing its own check, which this comparison does not judge by.
        // Any other code is a build that never got as far as measuring (design section 9).
        return printed.ExitCode is ExitCode.Ok or ExitCode.ScenarioFailed
            ? MeasurementsIn(printed)
            : throw MeasuredNothing(printed, $"it exited {printed.ExitCode}");
    }

    private Dictionary<string, ScenarioMeasurement> MeasurementsIn(Printed printed)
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

        var measured = new Dictionary<string, ScenarioMeasurement>(report.Scenarios.Count, StringComparer.Ordinal);
        foreach (var scenario in report.Scenarios)
        {
            if (scenario is null || string.IsNullOrWhiteSpace(scenario.Scenario))
            {
                throw MeasuredNothing(printed, "it reported a scenario with no name");
            }

            // A scenario reported twice would leave the comparison judging one of two numbers and saying
            // nothing about the other, so it is the end of this pass rather than a number quietly dropped.
            if (!measured.TryAdd(scenario.Scenario, MeasurementOf(scenario)))
            {
                throw MeasuredNothing(printed, $"it reported '{scenario.Scenario}' more than once");
            }
        }

        return measured;
    }

    // The five numbers a report gives for a scenario are the five a measurement holds, so a pass answers
    // with what econ bench itself judges a measurement by (ScenarioMeasurement, ScenarioReport).
    private static ScenarioMeasurement MeasurementOf(ScenarioReport scenario) =>
        new(
            scenario.MedianNanoseconds,
            scenario.Percentile99Nanoseconds,
            scenario.MaximumNanoseconds,
            scenario.Hitches,
            scenario.AllocatedBytes);

    private Printed WhatItPrinted()
    {
        try
        {
            return Pass.Run(Timeout);
        }
        catch (TimeoutException stuck)
        {
            throw new InvalidOperationException(
                $"The build at '{Econ}' did not finish its pass within {Timeout} and was stopped. "
                + $"Command: {Pass.CommandLine}.",
                stuck);
        }
    }

    /// <summary>
    /// The baseline file every pass is given: a path nothing is at, so no stored baseline of this machine
    /// takes any part in a comparison (work/bench-ab/questions.md, A2). Without it a pass read
    /// <c>benchmarks/baselines.jsonl</c> under the folder econ was run in - the folder a pass inherits - and
    /// one junk line there ended a whole A/B run at exit 3 in its first pair (work/bench-ab/progress.md,
    /// T17). A pass then fails on the missing baseline and exits 1, which is read and not obeyed (A3). Named
    /// on the command line rather than left to the folder, because the command line is what a failure carries
    /// to its reader; rooted, so it says the same wherever econ was run; and under this machine's temporary
    /// folder, beside where its base builds are kept, because that is where what is nobody's work belongs.
    /// </summary>
    private static readonly string NoStoredBaseline =
        Path.Combine(Path.GetTempPath(), "economicon-no-stored-baseline", "baselines.jsonl");

    internal IReadOnlyList<string> Only { get; init; } = [];

    private ChildProcess Pass
    {
        get
        {
            var arguments = new List<string> { Econ, "bench", Suite, "--json", "--baselines", NoStoredBaseline };
            foreach (var scenario in Only)
            {
                arguments.Add("--only");
                arguments.Add(scenario);
            }

            // Both builds measure the suite as one pass. A comparison is a ratio between two builds, and the
            // base build may be of a commit from before a suite's scenarios were measured in children of
            // their own: a pass of this build per scenario against a pass of that one in one process would
            // carry the difference between the two ways into every ratio (questions.md, A2).
            return new ChildProcess("dotnet", arguments) { MeasuringTheSuiteInOneProcess = true };
        }
    }

    private InvalidOperationException MeasuredNothing(Printed printed, string why) =>
        new($"The build at '{Econ}' measured nothing: {why}. Command: {Pass.CommandLine}. It printed on "
            + $"{printed.OnBothStreams}.");
}
