// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <c>econ run --json</c> prints: a short summary of the run and not its report. Whether it passed,
/// where its folder is, how far it got, and its two lists - the claims that did not hold and the engine
/// errors, and the watches it was asked for - each a page at most with the total beside it. The world it
/// kept is named where it kept one and null where it did not, as the report names it. The packs its world was
/// built from are listed as <c>econ content validate</c> lists them, so a reader of the answer alone sees
/// which content the run read, beside the packs a save it loaded was made with, or null where it loaded
/// none. Beside those, the code that save was made with - which build of which mod the state came from - and
/// the verdict on whether it moved, null where nothing moved, so a rebuilt mod is a field and not only a line
/// of prose. The file it wrote the world to is named where it was asked for one and null where it was not. Everything in full, in each field's own type, is in <c>report.json</c> in the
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
    SavedPackListing? SavedWith,
    SavedCodeListing? SavedCode,
    SavedCodeChanged? CodeChanged,
    string? Saved,
    RunClaims Assertions,
    RunErrors Errors,
    CommandCounts Commands,
    RunWatchSummary? Watches,
    RunInvariants Invariants,
    RunBrokenRules BrokenRules,
    RunRuleFailures RuleFailures)
{
    /// <summary>The run as it stands once it has finished, with its lists cut to the scenario's page size.</summary>
    public static RunSummary Of(ScenarioRun run, ScenarioFile scenario, string? savedTo = null)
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
            run.TicksPlayed,
            scenario.Ticks,
            run.SystemCount,
            PackListing.Of(run.Packs, skipped: 0, pageSize),
            TheSavedPacksOf(run, pageSize),
            TheSavedCodeOf(run, pageSize),
            SavedCodeChanged.Of(run.Loaded?.Metadata.Content?.TheCodeDifferenceFrom(run.Fingerprint)),
            savedTo,
            RunClaims.Of(run.Claims, pageSize),
            RunErrors.Of(run.Errors, pageSize),
            CommandCounts.Of(run.Commands),
            RunWatchSummary.Of(run.Watches),
            RunInvariants.Of(run.World, pageSize),
            RunBrokenRules.Of(run.BrokenRules, pageSize),
            RunRuleFailures.Of(run.World.Rules, pageSize));
    }

    // Only a run that loaded a save has packs it was saved with, and only a save whose writer recorded the
    // content fingerprint names them: anything else leaves the field out rather than listing nothing.
    private static SavedPackListing? TheSavedPacksOf(ScenarioRun run, int pageSize) =>
        run.Loaded?.Metadata.Content is { } content
            ? SavedPackListing.Of(content.Packs, skipped: 0, pageSize)
            : null;

    // Which build of which mod the state came from, beside the packs above. A save of packs that brought no
    // code is a list of none rather than no list: the save says what it was made with either way, and only a
    // run that loaded none has nothing to answer with.
    private static SavedCodeListing? TheSavedCodeOf(ScenarioRun run, int pageSize) =>
        run.Loaded?.Metadata.Content is { } content
            ? SavedCodeListing.Of(content.Code, skipped: 0, pageSize)
            : null;
}
