// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <c>econ run --json</c> prints: a short summary of the run and not its report. Whether it passed,
/// where its folder is, how far it got, and its two lists - the claims that did not hold and the engine
/// errors, and the watches it was asked for - each a page at most with the total beside it. The world it
/// kept is named where it kept one and null where it did not, as the report names it. The packs its world was
/// built from are listed as <c>econ content validate</c> lists them, so a reader of the answer alone sees
/// which content the run read. Everything in full, in each field's own type, is in <c>report.json</c> in the
/// folder this names.
/// </summary>
internal sealed record RunSummary(
    string Scenario,
    bool Pass,
    string RunId,
    string Folder,
    string Report,
    string? Snapshot,
    string Replay,
    ulong Seed,
    long TicksRun,
    int Ticks,
    int Systems,
    PackListing Packs,
    RunClaims Assertions,
    RunErrors Errors,
    CommandCounts Commands,
    RunWatchSummary? Watches,
    RunInvariants Invariants,
    RunBrokenRules BrokenRules,
    RunRuleFailures RuleFailures)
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
            run.KeptSnapshot,
            RunFiles.Replay,
            scenario.Seed.Value,
            run.TicksRun,
            scenario.Ticks,
            run.SystemCount,
            PackListing.Of(run.Packs, skipped: 0, pageSize),
            RunClaims.Of(run.Claims, pageSize),
            RunErrors.Of(run.Errors, pageSize),
            CommandCounts.Of(run.Commands),
            RunWatchSummary.Of(run.Watches),
            RunInvariants.Of(run.World, pageSize),
            RunBrokenRules.Of(run.BrokenRules, pageSize),
            RunRuleFailures.Of(run.World.Rules, pageSize));
    }
}
