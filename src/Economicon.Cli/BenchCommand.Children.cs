// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// How <c>econ bench</c> measures one scenario of a suite in a child econ of its own: when it starts one,
/// what it hands the child of the run it belongs to, and what it keeps of what the child measured, so a
/// scenario after it whose limit names it is read against those numbers (goal.md, <c>Done when</c>, items 1
/// and 2).
/// </summary>
internal static partial class BenchCommand
{
    // One scenario measured in a child of its own: under the options the run was started with, and under the
    // time limit of a pass of that one scenario rather than of the whole suite (PassTimeLimit).
    private static ScenarioReport MeasuredInAChild(
        EconLaunch launch, BenchOptions options, BenchmarkScenario scenario, BaselineFile baselines,
        Machine machine, bool recording, Dictionary<string, ScenarioMeasurement> measured)
    {
        var inAChild = new ScenarioPass(
            launch, options.Suite, scenario.Name, PassTimeLimit.OfAPassOf([scenario], options.Nightly))
        {
            Options = options.WhatAChildIsGiven(
                recording && NoBaselineIsStoredFor(
                    baselines, machine, scenario, besideTheRestOfItsSuite: false),
                WhatItsLimitsAreReadAgainst(scenario, measured)),
        }.Report();

        WhatTheChildMeasured(inAChild, measured);
        return inAChild;
    }

    // What the pass this run belongs to had measured before it: nothing in a run that measures its whole
    // suite, and what the parent handed over in a child, which measures one scenario and can measure no
    // other, so a limit that names another is read against the numbers the parent passes (T5).
    private static Dictionary<string, ScenarioMeasurement> WhatThePassHasMeasuredAlready(
        BenchOptions options, int scenarios)
    {
        var measured = new Dictionary<string, ScenarioMeasurement>(scenarios, StringComparer.Ordinal);
        foreach (var earlier in options.MeasuredEarlierInThePass)
        {
            measured[earlier.Scenario] = earlier.Measurement;
        }

        return measured;
    }

    // What the scenarios this one's limits name measured earlier in the pass, for the child to read them
    // against. A limit that names a scenario the pass has not run hands over nothing, and the child reports
    // no reading and fails the scenario, exactly as a pass in one process does (ScenarioJudgement).
    private static List<MeasuredEarlier> WhatItsLimitsAreReadAgainst(
        BenchmarkScenario scenario, Dictionary<string, ScenarioMeasurement> measured)
    {
        var named = new List<MeasuredEarlier>(2);
        foreach (var name in new[] { scenario.MedianLimit?.OfScenario, scenario.AddedCostLimit?.OfScenario })
        {
            if (name is not null
                && !named.Exists(earlier => string.Equals(earlier.Scenario, name, StringComparison.Ordinal))
                && measured.TryGetValue(name, out var itsPass))
            {
                named.Add(MeasuredEarlier.Of(name, itsPass));
            }
        }

        return named;
    }

    // What a child measured, kept as this pass's own record of it, so a scenario after it whose limit names
    // it is read against the numbers the report carries. A child that measured nothing says so by carrying no
    // process it was measured in, and has no numbers to keep (ScenarioPass, T4).
    private static void WhatTheChildMeasured(
        ScenarioReport row, Dictionary<string, ScenarioMeasurement> measured)
    {
        if (row.MeasuredIn is null)
        {
            return;
        }

        // The first of a name, should a suite hold it twice, as a pass in one process keeps it (JudgementOf).
        measured.TryAdd(
            row.Scenario,
            new ScenarioMeasurement(
                row.MedianNanoseconds,
                row.Percentile99Nanoseconds,
                row.MaximumNanoseconds,
                row.Hitches,
                row.AllocatedBytes));
    }

    // How a child that measures one scenario of this run is started, or none when this run measures its
    // scenarios in the process it was started in. A run that selects exactly one scenario is the run a child
    // itself is, so it measures here and a child never starts a child of its own.
    private static EconLaunch? HowAChildOfThisRunIsStarted(
        BenchOptions options, List<BenchmarkScenario> ofTheSuite) =>
        ofTheSuite.Count > 1 ? options.ChildLaunch : null;
}
