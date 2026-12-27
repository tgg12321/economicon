// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What one scenario's pass of <c>econ bench</c> left behind, as its report: what the verb judged, and beside
/// it what the scenario says about its own pass.
/// </summary>
internal static class PassLeft
{
    // What the scenario says about its own pass goes beside what the verb made of it. All read after the
    // pass, so nothing a scenario does to say what it produced, what it counted, what its systems took or
    // what its world's state came to is measured. A scenario that ran a world hands over its systems' raw
    // times; the numbers a report carries are taken from them here, by the rule a tick's are taken by.
    public static ScenarioReport Of(
        BenchmarkScenario scenario, ScenarioJudgement judgement, RecordedRun? recorded, TimeProvider time,
        Machine machine, string? measuredUnder, bool sharedItsProcessWithTheRest) =>
        ScenarioReport.Of(
            judgement,
            recorded,
            scenario.Produced?.Invoke(),
            scenario.Counts?.Invoke(),
            SystemsOf(scenario, time),
            scenario.StateHashes?.Invoke()) with
        {
            // The window it was measured over and the policy it was judged by, so a reader can tell two rows
            // of unlike windows apart and knows which baseline this one would be compared with
            // (goal.md, *Visibility*). A pass in this process is never the one that judges a build against
            // another build: that mode measures nothing here (BenchCommand.RunOnTheHost).
            Judged = ScenarioJudged.Of(
                scenario,
                machine,
                judgedAgainstABuild: false,
                measuredUnder,
                judgement.TimeBudgetsJudged,

                // A nightly run holds every row to its own runner baseline, so the row says so whether or
                // not the scenario itself declares it (ScenarioJudgement).
                aBaselineDifferenceFailsTheRun: !judgement.TimeBudgetsJudged),
            // Said of the scenario rather than once for the run, so a row read out of the report on its own
            // still says what its numbers carry (goal.md, *Visibility*). A child's row is kept as the child
            // wrote it, and a child measures one scenario, so a suite run's rows say it of themselves.
            MeasuredIn = sharedItsProcessWithTheRest
                ? ScenarioReport.WithTheRestOfItsSuite
                : ScenarioReport.AProcessOfItsOwn,
            ParallelWork = scenario.ParallelWork,
            LastTick = LastTickOf(scenario),
            Saves = SavesOf(scenario, time),
            Publications = PublicationsOf(scenario),

            // Built by the pass itself, after both of its byte readings: a drawn scenario's over-budget
            // frames are the pass's own evidence and no scenario declares them (ScenarioMeasurement).
            FrameHitches = judgement.Measurement.FrameHitches,
        };

    // What the pass's last tick reported about itself, as an object of the report rather than text in it.
    // Cloned off the document that parsed it, which is thrown away here: the element outlives it.
    private static JsonElement? LastTickOf(BenchmarkScenario scenario)
    {
        if (scenario.LastTickJson?.Invoke() is not { } reported)
        {
            return null;
        }

        using var parsed = JsonDocument.Parse(reported);
        return parsed.RootElement.ValueKind == JsonValueKind.Null ? null : parsed.RootElement.Clone();
    }

    // What the publications of the world a scenario ran cost it, or none when its world has none. The times
    // come in nanoseconds already, as the world's own metric records them.
    private static PublicationReport? PublicationsOf(BenchmarkScenario scenario) =>
        scenario.Publications?.Invoke() is { } publications ? PublicationReport.Of(publications) : null;

    // Every save a scenario took while it ran, or none when it saved nothing. The times come in the units of
    // the clock the scenario was handed, which is this one.
    private static List<SaveReport>? SavesOf(BenchmarkScenario scenario, TimeProvider time) =>
        scenario.Saves?.Invoke() is { Count: > 0 } saves
            ? SaveReport.Of(saves, time.TimestampFrequency)
            : null;

    // What each system of the world a scenario ran took, or none when it ran no world or its world has no
    // systems. The times come in the units of the clock the scenario was handed, which is this one.
    private static List<SystemReport>? SystemsOf(BenchmarkScenario scenario, TimeProvider time) =>
        scenario.Systems?.Invoke() is { Count: > 0 } systems
            ? SystemReport.Of(systems, time.TimestampFrequency)
            : null;
}
