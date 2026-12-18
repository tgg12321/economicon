// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ run &lt;scenario&gt;</c>: reads the scenario file, builds its world from the modules the
/// catalog has for the ones it names, runs its ticks, and leaves a run folder holding the report, the log
/// and the trace it was asked for. With <c>--peers N</c> it plays the same file as N peers of one game
/// instead and compares their state at every checkpoint (<see cref="ScenarioPeers"/>).
/// <see cref="Program"/> dispatches to it.
/// </summary>
internal static partial class RunCommand
{
    internal static int Run(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, ModuleCatalog catalog)
    {
        if (!TheCommandLine(options, out var line))
        {
            error.WriteLine($"Usage: {Verbs.Run.Usage}. Got: econ run {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        if (line.Peers is { } asked && !APeerCountOneRunPlays(asked, error))
        {
            return ExitCode.UsageError;
        }

        if (line.Peers is not null && line.Options.WritesTrace)
        {
            error.WriteLine("Cannot run as peers with --trace: a peered run writes no run folder to hold a trace.");
            return ExitCode.UsageError;
        }

        if (line.Peers is not null && (line.KeepsSnapshot || line.Watches.Count > 0))
        {
            error.WriteLine("Cannot run as peers with --snapshot or --watch: a peered run writes no run folder to hold them.");
            return ExitCode.UsageError;
        }

        ScenarioFile scenario;
        try
        {
            scenario = ScenarioFile.ReadFrom(line.Options.Scenario);

            // Looked up and not made: a scenario naming a module the catalog has not is refused before a
            // run folder exists, and the run then builds a module of its own for every world it plays.
            catalog.RefuseWhatItHasNot(scenario);
        }
        catch (InvalidOperationException refused)
        {
            error.WriteLine(refused.Message);
            return ExitCode.UsageError;
        }

        return line.Peers is { } peerCount
            ? RunTheScenarioAsPeers(scenario, catalog, peerCount, line.Options, output, error, time)
            : RunTheScenario(scenario, catalog, line, output, error, time);
    }

    private static int RunTheScenario(
        ScenarioFile scenario, ModuleCatalog catalog, RunCommandLine line, TextWriter output, TextWriter error,
        TimeProvider time)
    {
        var shared = line.Options;
        using var jobs = new JobScheduler(
            shared.JobThreads ?? scenario.Settings.WorkerThreads ?? JobThreads.Default);
        var folder = RunFolder.New(shared.RunsFolder, time);
        ScenarioRun? run;
        try
        {
            run = TheRunStarted(scenario, catalog, folder, time, jobs, line, error);
        }
        catch (ScenarioContentException cannotLoadTheContent)
        {
            return TheContentFaultsOf(cannotLoadTheContent, scenario, shared, output, error);
        }
        if (run is null)
        {
            return ExitCode.UsageError;
        }

        return TheTicksOf(run, scenario, shared, output);
    }

    // Every tick the scenario asked for, and then what the run leaves behind it: the summary a tool reads or
    // the lines a person does, over the report the run has been writing as it went.
    private static int TheTicksOf(ScenarioRun run, ScenarioFile scenario, RunOptions line, TextWriter output)
    {
        using (run)
        {
            for (var tick = 0; tick < scenario.Ticks && run.AdvanceTick(); tick++)
            {
                // Every tick's own work is the run's: it records what the tick cost and writes the hash of a
                // checkpoint into the report as it goes.
            }

            var exitCode = run.Finish();
            if (line.AnswersInJson)
            {
                JsonAnswer.Write(
                    output,
                    JsonSerializer.Serialize(RunSummary.Of(run, scenario), EconJsonContext.Default.RunSummary));
            }
            else
            {
                Say(run, scenario, output);
            }

            return exitCode;
        }
    }

    // A page of the faults for a person to read, and the same page as the record a tool reads, bounded as
    // econ content validate bounds its own fault list.
    private static int TheContentFaultsOf(
        ScenarioContentException refused, ScenarioFile scenario, RunOptions line, TextWriter output,
        TextWriter error)
    {
        var faults = FaultListing.Of(refused.Faults, skipped: 0, scenario.Settings.PageSize);
        error.WriteLine(refused.Message);
        foreach (var fault in faults.Shown)
        {
            error.WriteLine($"  {ContentError.NameOf(fault.Stage)} {fault}");
        }

        if (line.AnswersInJson)
        {
            JsonAnswer.Write(
                output, JsonSerializer.Serialize(RunRefusal.Of(faults), EconJsonContext.Default.RunRefusal));
        }

        return ExitCode.ContentFaults;
    }

    // What a run cannot start on is wrong with what it was asked for, not with the engine: the scenario's
    // own modules, a claim or a watch on state the world has not, an order the world cannot take. Each
    // message already names the file or the query and the part of it that is wrong.
    private static ScenarioRun? TheRunStarted(
        ScenarioFile scenario, ModuleCatalog catalog, RunFolder folder, TimeProvider time, JobScheduler jobs,
        RunCommandLine line, TextWriter error)
    {
        try
        {
            return ScenarioRun.Start(
                scenario, catalog, folder, time, jobs, line.Options.WritesTrace,
                line.Options.CapturesHitches, line.KeepsSnapshot, line.Watches, line.From);
        }
        catch (WorldLoadException cannotLoad)
        {
            error.WriteLine($"Cannot run '{scenario.Path}': {cannotLoad.Message}");
        }
        catch (InvalidOperationException claimsWhatIsNotThere)
            when (claimsWhatIsNotThere is not ScenarioContentException)
        {
            error.WriteLine(claimsWhatIsNotThere.Message);
        }
        catch (ArgumentException cannotBeWatched)
        {
            error.WriteLine(cannotBeWatched.Message);
        }

        return null;
    }

    // The same facts the JSON summary holds, for a person to read, and bounded the same way.
    private static void Say(ScenarioRun run, ScenarioFile scenario, TextWriter output)
    {
        var ticks = FormattableString.Invariant(
            $"{run.TicksRun} of {scenario.Ticks} ticks of {run.SystemCount} systems, seed {scenario.Seed.Value}");
        output.WriteLine($"Ran '{scenario.Name}': {ticks}. {(run.Passed ? "Pass" : "Fail")}.");
        output.WriteLine($"Run {run.Folder.RunId} written to {run.Folder.Path}");
        SayWhichPacksBuiltIt(PackListing.Of(run.Packs, skipped: 0, scenario.Settings.PageSize), output);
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

    // The options econ run alone takes, taken here, and the ones it shares with econ sweep taken by
    // RunOptions, as the sweep takes its own seed range (SweepCommand.TheCommandLine).
    private static bool TheCommandLine(string[] options, out RunCommandLine line)
    {
        var shared = new RunOptions();
        var peers = default(int?);
        var keepsSnapshot = false;
        var watches = new List<StateQuery>();
        var from = 0L;
        var rest = options.AsSpan();
        while (rest.Length > 0)
        {
            int took;
            switch (rest)
            {
                case ["--peers", var count, ..] when APeerCount(count, out var asked):
                    peers = asked;
                    took = 2;
                    break;
                case ["--snapshot", ..]:
                    keepsSnapshot = true;
                    took = 1;
                    break;

                // A watch that is not a query falls through to the usage line, as every other option
                // whose value is not what it takes does (questions.md, A6).
                case ["--watch", var watched, ..]
                    when StateQuery.ReasonItIsNotAQuery(watched, out var query) is null:
                    watches.Add(query);
                    took = 2;
                    break;
                case ["--from", var index, ..] when IsACount(index, out from):
                    took = 2;
                    break;
                default:
                    took = shared.Take(rest);
                    break;
            }

            if (took == 0)
            {
                line = new RunCommandLine(shared, keepsSnapshot, watches, from, peers);
                return false;
            }

            rest = rest[took..];
        }

        line = new RunCommandLine(shared, keepsSnapshot, watches, from, peers);
        return shared.Scenario.Length > 0;
    }

    private static bool APeerCount(string text, out int count) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count);

    private static bool IsACount(string text, out long count) =>
        long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count);

    private sealed record RunCommandLine(
        RunOptions Options, bool KeepsSnapshot, IReadOnlyList<StateQuery> Watches, long From, int? Peers);
}
