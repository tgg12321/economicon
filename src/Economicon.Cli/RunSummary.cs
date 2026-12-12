// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <c>econ run --json</c> prints: a short summary of the run and not its report. Whether it passed,
/// where its folder is, how far it got, and its two lists - the claims that did not hold and the engine
/// errors - each a page at most with the total beside it. Everything in full, in each field's own type, is
/// in <c>report.json</c> in the folder this names.
/// </summary>
internal sealed record RunSummary(
    string Scenario,
    bool Pass,
    string RunId,
    string Folder,
    string Report,
    string Replay,
    ulong Seed,
    long TicksRun,
    int Ticks,
    int Systems,
    RunClaims Assertions,
    RunErrors Errors,
    CommandCounts Commands,
    RunInvariants Invariants,
    RunBrokenRules BrokenRules)
{
    /// <summary>The run as it stands once it has finished, with its lists cut to the scenario's page size.</summary>
    public static RunSummary Of(ScenarioRun run, ScenarioFile scenario)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(scenario);

        var pageSize = scenario.Settings.PageSize;
        return new(
            scenario.Name.ToString(),
            run.Passed,
            run.Folder.RunId,
            run.Folder.Path,
            RunFiles.Report,
            RunFiles.Replay,
            scenario.Seed.Value,
            run.TicksRun,
            scenario.Ticks,
            run.SystemCount,
            RunClaims.Of(run.Claims, pageSize),
            RunErrors.Of(run.Errors, pageSize),
            CommandCounts.Of(run.Commands),
            RunInvariants.Of(run.World, pageSize),
            RunBrokenRules.Of(run.BrokenRules, pageSize));
    }
}
