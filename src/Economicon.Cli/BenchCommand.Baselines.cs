// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ bench</c> does with this machine's stored baselines: reading them and what recording asks of
/// them before anything is measured, composing the shape a pass is stored and looked up under, and judging a
/// pass against the baseline that shape finds (work/m4-frame-bench/progress.md, T8).
/// </summary>
internal static partial class BenchCommand
{
    // The baselines of this machine, and what recording asks of them, are read before anything is measured:
    // a file that cannot be read, or a suite with nothing left to record, stops the run before its first tick.
    private static int MeasureOnTheHost(
        BenchOptions options, BenchmarkHost host, List<BenchmarkScenario> ofTheSuite, TextWriter output,
        TextWriter error, TimeProvider time)
    {
        BaselineFile baselines;
        BaselineRecording? recording = null;
        try
        {
            // The path is made absolute here and nowhere else: every message, the report and both files name
            // the one path, and a path the operating system cannot make sense of is an engine error before
            // anything is measured.
            options = options with { BaselineFilePath = BaselineFiles.FullPathOf(options.BaselineFilePath) };
            baselines = BaselineFile.ReadFrom(options.BaselineFilePath);

            // The same for the pictures' folder, which is made here too: a pass that cannot keep its
            // pictures is not spent first.
            if (options.Pictures is { } asked)
            {
                options = options with { Pictures = PictureFiles.Folder(asked) };
            }

            // Recording needs somewhere to record: a suite whose every scenario already has a baseline here
            // has nothing to ask for, and a stored baseline is never written over (goal.md, *Decisions
            // already made*).
            if (options.Record)
            {
                if (BaselinesOfEveryScenario(baselines, host.Machine, ofTheSuite) is { } alreadyStored)
                {
                    error.WriteLine(
                        $"Every scenario of '{options.Suite}' already has a baseline for {host.Machine}: "
                        + $"{alreadyStored}. A stored baseline is never written over: remove the entry from "
                        + $"'{options.BaselineFilePath}' and record it again. Nothing was measured.");
                    return ExitCode.UsageError;
                }

                recording = BaselineRecording.ReadFrom(baselines, options.BaselineFilePath);
            }
        }
        catch (InvalidOperationException cannotRead)
        {
            return AnEngineError(error, cannotRead.Message);
        }

        return MeasureSuite(options, baselines, recording, host, ofTheSuite, output, error, time);
    }

    // The scenarios of the suite, named in one line, when every one of them has a baseline for this machine;
    // none when at least one has not.
    private static string? BaselinesOfEveryScenario(
        BaselineFile baselines, Machine machine, List<BenchmarkScenario> ofTheSuite)
    {
        var stored = new List<string>(ofTheSuite.Count);
        foreach (var scenario in ofTheSuite)
        {
            if (NoBaselineIsStoredFor(baselines, machine, scenario))
            {
                return null;
            }

            stored.Add(scenario.Name);
        }

        return string.Join(", ", stored);
    }

    // Whether this machine has nowhere yet to record this scenario, which is both what makes a recording run
    // worth starting and what a child of one is asked to record.
    //
    // A scenario that declares a shape says what it was measured under only after its pass, so whether this
    // machine holds a baseline for the identity it is about to measure under cannot be known here. It is read
    // as "not stored", which measures a pass that may then turn out to have one: a run too many costs a pass,
    // and refusing to run costs the baseline (T8).
    private static bool NoBaselineIsStoredFor(
        BaselineFile baselines, Machine machine, BenchmarkScenario scenario) =>
        scenario.MeasuredUnder is not null || baselines.Of(machine, scenario.Name) is null;

    // The whole of what a pass was measured under beyond the machine: what the scenario says it drew under
    // and the clock the pass timed it on, which the pass chooses and the scenario cannot know
    // (ScenarioMeasurement.TimingMetric).
    //
    // A scenario that declares no shape is identified by its name and the machine alone, which is what every
    // baseline committed before shapes existed is stored under (T8) - except under the nightly clock. That
    // one is the run's choice and not the scenario's, so a pass timed on it says so whether or not the
    // scenario declares anything: without that, a nightly pass of such a scenario would be read against, and
    // could record over, the baseline of the clock the scenario is measured on when nothing asks otherwise
    // (T9).
    private static string? ShapeOf(BenchmarkScenario scenario, ScenarioMeasurement measurement) =>
        (scenario.MeasuredUnder?.Invoke(), measurement.TimingMetric) switch
        {
            ({ } declared, var clock) => $"{declared}, {clock}",
            (null, ScenarioMeasurement.TheCpuFrameLessItsWait) => ScenarioMeasurement.TheCpuFrameLessItsWait,
            _ => null,
        };

    // A scenario that limits its median to a share of another's, or allows it to add a share of another's,
    // is read against what that one measured earlier in this pass, on this machine and under this load: the
    // dictionary holds every scenario of the pass so far by name, and this one is added to it.
    private static ScenarioJudgement JudgementOf(
        BenchmarkScenario scenario, ScenarioMeasurement measurement, BaselineFile baselines, Machine machine,
        string? measuredUnder, Dictionary<string, ScenarioMeasurement> measured, bool nightly)
    {
        var judgement = ScenarioJudgement.Of(
            scenario,
            measurement,
            baselines.Of(machine, scenario.Name, measuredUnder),
            scenario.MedianLimit is { } limit ? measured.GetValueOrDefault(limit.OfScenario) : null,
            scenario.AddedCostLimit is { } allowance ? measured.GetValueOrDefault(allowance.OfScenario) : null,
            new BaselineShape(
                measuredUnder, baselines.StoredUnderOtherShapes(machine, scenario.Name, measuredUnder)),
            nightly);

        // The first of a name, should a suite hold it twice: what a limit is read against is then the one a
        // reader finds first in the report.
        measured.TryAdd(scenario.Name, measurement);
        return judgement;
    }
}
