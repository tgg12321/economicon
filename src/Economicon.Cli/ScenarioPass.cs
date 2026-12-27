// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// One scenario of a suite measured in a child econ of this same build, and the whole report that child
/// printed for it. What an earlier scenario left in the runtime is then in no later scenario's numbers
/// (goal.md, <c>Why</c>): the child measures the scenario, judges it, looks its baseline up and records it,
/// all on the one path a run of a single scenario is on today, and the parent only reads back what the child
/// said and keeps it in the suite's order.
/// </summary>
/// <param name="Launch">How the child is started, which is how this process was started
/// (<see cref="EconLaunch"/>).</param>
/// <param name="Suite">The suite the scenario is in, as the verb's own first argument.</param>
/// <param name="Scenario">The scenario's <c>pack:name</c>, which is the one the child is asked for.</param>
/// <param name="Timeout">
/// How long the child may take before it is stopped and the scenario is given up on. It has to cover a cold
/// start of the runtime as well as the scenario's own ticks, and the number is the caller's because a mod's
/// scenario is as long as the mod made it (<see cref="PassTimeLimit"/>).
/// </param>
internal sealed record ScenarioPass(EconLaunch Launch, string Suite, string Scenario, TimeSpan Timeout)
{
    /// <summary>
    /// Measures the scenario in a child and answers the report the child printed for it, or one failed
    /// scenario when the child could not be started, did not come back, or printed something that is not
    /// that scenario's report. Nothing a child does ends the suite: the scenarios after it still run
    /// (goal.md, <c>Done when</c>, item 3).
    /// </summary>
    public ScenarioReport Report()
    {
        try
        {
            return ReportIn(Child.Run(Timeout));
        }
        catch (TimeoutException stuck)
        {
            // Already stopped, with everything it started (ChildProcess.Run), and the message names the
            // limit and the command line.
            return OneFailedScenario(stuck.Message);
        }
        catch (InvalidOperationException cannotStart)
        {
            // No program of that name on this machine, or no folder to run it in: the one thing a child can
            // fail at before it is a process at all (ChildProcess.Started).
            return OneFailedScenario(cannotStart.Message);
        }
    }

    /// <summary>
    /// What a finished child left behind, read as the report of the one scenario it was asked for. Separate
    /// from running it, so every field of a report and every way of failing is readable without a build of
    /// each shape to start.
    /// </summary>
    internal ScenarioReport ReportIn(Printed printed)
    {
        // 0 is a pass and 1 is the scenario failing its own check, which is the child's verdict on the
        // scenario and comes back as the child reported it. Any other code is a child that never got as far
        // as measuring, a child that died among them (design section 9).
        if (printed.ExitCode is not (ExitCode.Ok or ExitCode.ScenarioFailed))
        {
            return ItMeasuredNothing($"it exited {printed.ExitCode}", printed);
        }

        // The report is the whole of standard output under --json, so the output is read as one object and
        // not searched for one: anything else there means this is not a report of this engine's econ.
        if (printed.StandardOutput.AsSpan().IsWhiteSpace())
        {
            return ItMeasuredNothing("it printed no report on standard output", printed);
        }

        BenchReport? report;
        try
        {
            report = JsonSerializer.Deserialize(printed.StandardOutput, EconJsonContext.Default.BenchReport);
        }
        catch (JsonException notAReport)
        {
            return ItMeasuredNothing($"what it printed is not a report: {notAReport.Message}", printed);
        }

        // A deserializer is not a validator: an object of some other shape, and the JSON null, both come back
        // without a complaint and with nothing in them. The child was asked for one scenario, so one is what
        // its report has to hold, and this is where that is read while the command line and the output are
        // still to hand.
        if (report?.Scenarios is not [{ } only])
        {
            return ItMeasuredNothing($"it reported {TheScenariosOf(report)}", printed);
        }

        // Which process it was measured in is the parent's own knowledge: it started this child for this one
        // scenario, so the row says so whatever build the child is of (goal.md, Done when, item 2). A base
        // build of an older commit, which --against measures, says nothing of itself here.
        return string.Equals(only.Scenario, Scenario, StringComparison.Ordinal)
            ? only with { MeasuredIn = ScenarioReport.AProcessOfItsOwn }
            : ItMeasuredNothing($"it reported '{only.Scenario}'", printed);
    }

    // How many scenarios a report that does not hold the one scenario asked for holds, said the way the
    // reason reads: a report of another shape holds no scenarios at all.
    private static string TheScenariosOf(BenchReport? report) =>
        report?.Scenarios is { Count: var count } ? $"{count} scenarios" : "no scenarios";

    // A child that ran and measured nothing: what it printed on both streams is carried into its one
    // failure beside the command line, because nothing else of that child is left for a reader to look at.
    private ScenarioReport ItMeasuredNothing(string why, Printed printed) =>
        OneFailedScenario($"{why}. Command: {Child.CommandLine}. It printed on {printed.OnBothStreams}.");

    /// <summary>
    /// A child that left no report is one failed scenario and not the end of the pass: the rest of the
    /// suite still runs, and the exit code says a scenario failed (goal.md, <c>Done when</c>, item 3).
    /// </summary>
    private ScenarioReport OneFailedScenario(string why) =>
        new(
            Scenario,
            Passes: false,
            MedianNanoseconds: 0,
            Percentile99Nanoseconds: 0,
            MaximumNanoseconds: 0,
            Hitches: 0,
            AllocatedBytes: 0,
            BytesAllowed: 0,
            Baseline: null,
            Failures: [$"measured in a process of its own, which measured nothing: {why}"],
            AgainstTheBaseline: [],
            Recorded: null,
            Produced: null,
            Counts: null,
            Systems: null,
            FinalStateHash: null,
            StoreHashes: null);

    /// <summary>
    /// The options of the run this pass belongs to, which the child is given between the suite and
    /// <c>--only</c> so it measures the scenario under the line the run was started with
    /// (<see cref="BenchOptions.WhatAChildIsGiven"/>). None where the caller gives the child nothing of its
    /// own.
    /// </summary>
    public IReadOnlyList<string> Options { get; init; } = [];

    // The one scenario this pass asks a child of this build for, under --json so the whole of its standard
    // output is the report the parent reads back.
    private ChildProcess Child =>
        Launch.Starting(["bench", Suite, "--json", .. Options, "--only", Scenario]);
}
