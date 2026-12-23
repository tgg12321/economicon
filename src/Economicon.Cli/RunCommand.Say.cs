// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ run</c> prints for a person to read: the same facts its JSON summary holds, bounded the same
/// way, so neither answer says more about a run than the other.
/// </summary>
internal static partial class RunCommand
{
    // The same facts the JSON summary holds, for a person to read, and bounded the same way.
    private static void Say(ScenarioRun run, ScenarioFile scenario, TextWriter output)
    {
        var ticks = FormattableString.Invariant(
            $"{run.TicksPlayed} of {scenario.Ticks} ticks of {run.SystemCount} systems, seed {scenario.Seed.Value}");
        output.WriteLine($"Ran '{scenario.Name}': {ticks}. {(run.Passed ? "Pass" : "Fail")}.");
        output.WriteLine($"Run {run.Folder.RunId} written to {run.Folder.Path}");
        SayWhichPacksBuiltIt(PackListing.Of(run.Packs, skipped: 0, scenario.Settings.PageSize), output);
        SayWhichPacksTheSaveWasMadeWith(run.Loaded, scenario.Settings.PageSize, output);
        SayWhetherTheSavesCodeChanged(run.Loaded, run.Fingerprint, output);
        if (run.KeptSnapshot is { } snapshot)
        {
            output.WriteLine($"World kept as {snapshot}, which econ inspect answers queries on");
        }

        SayWhatTheWatchesSaw(run.Watches, output);
        SayWhatDidNotHold(run.Claims, peer: null, scenario.Settings.PageSize, output);
        SayWhatWasBroken(run, scenario.Settings.PageSize, output);
        SayWhichRulesFailed(run.World.Rules, scenario.Settings.PageSize, output);
        foreach (var error in run.Errors)
        {
            var where = FormattableString.Invariant(
                $"tick {error.Tick} in system '{error.System}' of module '{error.Module}'");
            output.WriteLine($"Engine error at {where}: {error.Message}");
        }
    }

    // Which content the run read, in load order and bounded like every other list a run prints: a scenario
    // that names no pack says so, so the line reads the same whether or not there was content.
    private static void SayWhichPacksBuiltIt(PackListing packs, TextWriter output)
    {
        var counted = Counted.Line(packs.Total, "pack", packs.Skipped, packs.Shown.Length);
        var named = packs.Shown.IsEmpty
            ? string.Empty
            : ": " + string.Join(", ", packs.Shown.Select(pack => $"{pack.Id} {pack.Version}"));
        output.WriteLine($"World built from {counted}{named}");
    }

    // The other half of a loaded world's content: which packs the save was made with, beside which packs
    // this run loaded, so the two can be read against each other (goal.md, "Visible load result"). A run
    // that loaded no save says nothing here.
    private static void SayWhichPacksTheSaveWasMadeWith(LoadedSave? loaded, int pageSize, TextWriter output)
    {
        if (loaded?.Metadata.Content is not { } content)
        {
            return;
        }

        var packs = SavedPackListing.Of(content.Packs, skipped: 0, pageSize);
        var counted = Counted.Line(packs.Total, "pack", packs.Skipped, packs.Shown.Length);
        var named = packs.Shown.IsEmpty
            ? string.Empty
            : ": " + string.Join(", ", packs.Shown.Select(pack => $"{pack.Id} {pack.Version}"));
        output.WriteLine($"Save made with {counted}{named}");
    }

    // A mod rebuilt under the version it already had is not a changed module, so the save loaded (goal.md,
    // "Saves"); what is left to say is which pack's code moved, which is the one thing about the load a
    // player cannot see for himself. Only the code part is asked about: a pack the save had and this run has
    // not is the two pack lines above, and the defs are the run's own content.
    private static void SayWhetherTheSavesCodeChanged(
        LoadedSave? loaded, ContentFingerprint now, TextWriter output)
    {
        if (loaded?.Metadata.Content?.TheCodeDifferenceFrom(now) is not { } changed)
        {
            return;
        }

        output.WriteLine(
            $"The mod code changed since the save was made: {changed.Expected} in the save, "
            + $"{changed.Found} in this run");
    }

    // Bounded the same way as the claims: a page of the changes the watches saw and then how many there
    // were in all, so a watch on state that changes every tick does not fill a shell. Every change is
    // in log.jsonl whatever is printed.
    private static void SayWhatTheWatchesSaw(RunWatches? watches, TextWriter output)
    {
        if (watches is null)
        {
            return;
        }

        var page = watches.Page;
        for (var at = 0; at < page.Listed.Count; at++)
        {
            var change = page.Listed[at];
            var values = change.Was is null
                ? FormattableString.Invariant($"{change.Changed} is gone")
                : FormattableString.Invariant($"{change.Changed} {change.Was} -> {change.Now}");
            output.WriteLine(FormattableString.Invariant(
                $"Watch {change.Watched} at tick {change.Tick} in '{change.System}': {values}"));
        }

        output.WriteLine(
            Counted.Line(page.Total, "watch change", page.Skipped, page.Listed.Count));
    }

    // Bounded (.claude/rules/visibility.md): a page of the claims that did not hold and then how many there
    // were in all, so a scenario of a thousand claims does not fill a shell with them. Every claim is in
    // report.json whatever is printed.
    private static void SayWhatDidNotHold(
        ReadOnlySpan<JudgedAssertion> claims, int? peer, int pageSize, TextWriter output)
    {
        // The same claims judged once per peer, so each line says whose they are; one world's run has no
        // peer to name and reads as it always has.
        var whose = peer is { } which ? FormattableString.Invariant($"of peer {which} ") : string.Empty;
        var failed = 0;
        foreach (var claim in claims)
        {
            if (claim.Held)
            {
                continue;
            }

            failed++;
            if (failed <= pageSize)
            {
                output.WriteLine($"Claim {whose}'{claim.Query}' {Said(claim)}");
            }
        }

        if (failed > 0)
        {
            output.WriteLine(FormattableString.Invariant(
                $"{failed} of {claims.Length} claims {whose}did not hold, {int.Min(failed, pageSize)} of them listed."));
        }
    }

    // Bounded as the claims are: a page of the rules the world broke and then how many there were in all.
    // Every one of them is in report.json whatever is printed.
    private static void SayWhatWasBroken(ScenarioRun run, int pageSize, TextWriter output)
    {
        var broken = run.BrokenRules;
        for (var i = 0; i < broken.Count && i < pageSize; i++)
        {
            var failure = broken[i];
            var where = failure.Source == failure.Invariant
                ? FormattableString.Invariant($"of module '{failure.Module}'")
                : FormattableString.Invariant($"in '{failure.Source}' of module '{failure.Module}'");
            output.WriteLine(FormattableString.Invariant(
                $"Rule '{failure.Invariant}' {where} broke on tick {failure.Tick}: {failure.Message}"));
        }

        if (broken.Count > pageSize)
        {
            output.WriteLine(FormattableString.Invariant(
                $"{broken.Count} rules broke, {pageSize} of them listed."));
        }
    }

    // Bounded as the broken rules are: a page of the rules that failed while the world ticked and then how
    // many the world holds. Every one the world held is in report.json whatever is printed. The ones it had
    // no room for get their own line, because they are occurrences and not entries: nothing was kept of them.
    private static void SayWhichRulesFailed(WorldRules rules, int pageSize, TextWriter output)
    {
        for (var index = 0; index < rules.FailureCount && index < pageSize; index++)
        {
            output.WriteLine(FormattableString.Invariant($"Rule failed at {rules.GetFailure(index)}"));
        }

        if (rules.FailureCount > pageSize)
        {
            output.WriteLine(FormattableString.Invariant(
                $"{rules.FailureCount} rules failed over {rules.RowsAbandoned} rows, {pageSize} of them listed."));
        }

        if (rules.FailuresDropped > 0)
        {
            output.WriteLine(FormattableString.Invariant(
                $"{rules.FailuresDropped} failures had no room to be held."));
        }
    }

    private static string Said(JudgedAssertion claim)
    {
        if (claim.Judged)
        {
            return FormattableString.Invariant(
                $"at tick {claim.Tick}: expected {AssertedValue.Written(claim.Kind, claim.Expected)}, was {AssertedValue.Written(claim.Kind, claim.Actual)}");
        }

        return claim.Reached
            ? FormattableString.Invariant(
                $"at tick {claim.Tick}: expected {AssertedValue.Written(claim.Kind, claim.Expected)}, and that state was not in the world")
            : FormattableString.Invariant($"was never judged: the run did not reach tick {claim.Tick}");
    }
}
