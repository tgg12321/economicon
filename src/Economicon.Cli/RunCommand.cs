// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Reports;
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

        if (WhatAPeeredRunCannotAlsoBeAskedFor(line) is { } cannot)
        {
            error.WriteLine($"Cannot run as peers with {cannot}");
            return ExitCode.UsageError;
        }

        return TheRunOf(line, catalog, output, error, time);
    }

    // The scenario read, the code its packs carry loaded, and then the run itself - or what stopped it
    // before a run folder existed, which is the scenario's own file or the code in its packs.
    private static int TheRunOf(
        RunCommandLine line, ModuleCatalog catalog, TextWriter output, TextWriter error, TimeProvider time)
    {
        ScenarioFile scenario;
        try
        {
            scenario = ScenarioFile.ReadFrom(line.Options.Scenario);
        }
        catch (InvalidOperationException cannotBeRead)
        {
            error.WriteLine(cannotBeRead.Message);
            return ExitCode.UsageError;
        }

        ScenarioModules modules;
        try
        {
            // The code its packs carry first: a scenario names a module a pack brings the same way it names
            // one the binary was built with, so both are in the catalog it is looked up against.
            modules = ScenarioCode.AddedTo(catalog, scenario, time);

            // Looked up and not made: a scenario naming a module the catalog has not is refused before a
            // run folder exists, and the run then builds a module of its own for every world it plays.
            modules.Catalog.RefuseWhatItHasNot(scenario);
        }
        catch (ScenarioContentException cannotLoadTheCode)
        {
            return TheContentFaultsOf(cannotLoadTheCode, scenario, line.Options, output, error);
        }
        catch (InvalidOperationException refused)
        {
            error.WriteLine(refused.Message);
            return ExitCode.UsageError;
        }

        // Installed once the two failures above are past, both of which econ answers itself and neither of
        // which leaves a report, and before any world is built: a failure while the content loads has to
        // leave one too. A line that named no reports folder installs none and ends as it did before.
        var ticks = new TheTickTheRunReached();
        using var guard = TheCrashGuardOfTheRun.InstalledFor(line.Options.Reports, time, ticks);

        return line.Peers is { } peerCount
            ? RunTheScenarioAsPeers(scenario, modules.Catalog, peerCount, line.Options, output, error, time)
            : RunTheScenario(scenario, modules, line, output, error, time, guard, ticks);
    }

    // What the command line asks for that a peered run cannot give, or null when it asks for none of it: peers
    // play against each other and write no run folder, so nothing that needs one belongs in the same command.
    private static string? WhatAPeeredRunCannotAlsoBeAskedFor(RunCommandLine line)
    {
        if (line.Peers is null)
        {
            return null;
        }

        if (line.Options.WritesTrace)
        {
            return "--trace: a peered run writes no run folder to hold a trace.";
        }

        if (line.KeepsSnapshot || line.Watches.Count > 0)
        {
            return "--snapshot or --watch: a peered run writes no run folder to hold them.";
        }

        return line.LoadFrom is not null || line.SaveTo is not null
            ? "--load or --save: peers each play the world their own packs build."
            : null;
    }

    private static int RunTheScenario(
        ScenarioFile scenario, ScenarioModules modules, RunCommandLine line, TextWriter output, TextWriter error,
        TimeProvider time, CrashGuard? guard, TheTickTheRunReached ticks)
    {
        var shared = line.Options;
        using var jobs = new JobScheduler(
            shared.JobThreads ?? scenario.Settings.WorkerThreads ?? JobThreads.Default);
        var folder = RunFolder.New(shared.RunsFolder, time);
        ScenarioRun? run;
        try
        {
            run = TheRunStarted(scenario, modules, folder, time, jobs, line, error);
        }
        catch (ScenarioContentException cannotLoadTheContent)
        {
            return TheContentFaultsOf(cannotLoadTheContent, scenario, shared, output, error);
        }
        if (run is null)
        {
            return ExitCode.UsageError;
        }

        // What a report of this run would hold, published now that the world stands and before the first
        // tick: a crash from here on names the packs it had loaded and the tick it had reached.
        TheCrashGuardOfTheRun.WhatThisRunIs(guard, ticks, run);
        if (shared.FailsOnPurpose)
        {
            FailOnPurpose.Now();
        }

        if (run.MissingFromTheSave is { } missing)
        {
            using (run)
            {
                return TheMissingSaveContentOf(missing, scenario, line, output, error);
            }
        }

        return TheTicksOf(run, scenario, line, output, error);
    }

    // Every tick the scenario asked for, and then what the run leaves behind it: the summary a tool reads or
    // the lines a person does, over the report the run has been writing as it went.
    private static int TheTicksOf(
        ScenarioRun run, ScenarioFile scenario, RunCommandLine line, TextWriter output, TextWriter error)
    {
        using (run)
        {
            for (var tick = 0; tick < scenario.Ticks && run.AdvanceTick(); tick++)
            {
                // Every tick's own work is the run's: it records what the tick cost and writes the hash of a
                // checkpoint into the report as it goes.
            }

            var exitCode = run.Finish();
            if (line.SaveTo is { } file && !TheWorldSavedTo(file, run, error))
            {
                return ExitCode.UsageError;
            }

            if (line.Options.AnswersInJson)
            {
                JsonAnswer.Write(
                    output,
                    JsonSerializer.Serialize(
                        RunSummary.Of(run, scenario, line.SaveTo), EconJsonContext.Default.RunSummary));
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

    // The state the run ended with, written where it was asked for: the fingerprint of the content it was
    // built over goes with it, which is what lets a load of it say what it was saved with and what it needs.
    private static bool TheWorldSavedTo(string file, ScenarioRun run, TextWriter error)
    {
        try
        {
            using var save = File.Create(file);
            SaveWriter.Write(save, new SaveContents
            {
                Snapshot = WorldSnapshot.Of(run.World),
                Modules = SavedModule.AllOf(run.World),
                Stores = SavedStoreVersion.AllOf(run.World),
                Content = run.Fingerprint,
                Session = run.SessionToSave(),
            });
            return true;
        }
        catch (IOException cannotWrite)
        {
            error.WriteLine($"Cannot save to '{file}': {cannotWrite.Message}");
        }
        catch (UnauthorizedAccessException cannotWrite)
        {
            error.WriteLine($"Cannot save to '{file}': {cannotWrite.Message}");
        }

        return false;
    }

    // A refused load: nothing of the save reached the world, so what is printed is the whole of what it
    // needs and this content has not, a page at a time with the total beside it, and the same list again as
    // the record a game or an agent reads (goal.md, "Save after a needed mod is removed").
    private static int TheMissingSaveContentOf(
        MissingContent missing, ScenarioFile scenario, RunCommandLine line, TextWriter output, TextWriter error)
    {
        var skipped = (int)Math.Min(line.From, int.MaxValue);
        var packs = MissingPackListing.Of(missing.Packs, skipped, scenario.Settings.PageSize);
        var ids = MissingIdListing.Of(missing.Ids, skipped, scenario.Settings.PageSize);
        error.WriteLine(missing.Reason);
        error.WriteLine(
            $"Nothing was loaded. {Counted.Line(packs.Total, "pack", packs.Skipped, packs.Shown.Length)} missing:");
        foreach (var pack in packs.Shown)
        {
            error.WriteLine($"  {pack}");
        }

        error.WriteLine($"{Counted.Line(ids.Total, "name", ids.Skipped, ids.Shown.Length)} missing:");
        foreach (var id in ids.Shown)
        {
            error.WriteLine(FormattableString.Invariant(
                $"  {id.Name}: {id.StateReferences} in state, {id.CommandReferences} in commands"));
        }

        if (line.Options.AnswersInJson)
        {
            JsonAnswer.Write(
                output,
                JsonSerializer.Serialize(
                    SaveRefusal.Of(packs, ids, missing.Reason), EconJsonContext.Default.SaveRefusal));
        }

        return ExitCode.SaveContentMissing;
    }

    // What a run cannot start on is wrong with what it was asked for, not with the engine: the scenario's
    // own modules, a claim or a watch on state the world has not, an order the world cannot take. Each
    // message already names the file or the query and the part of it that is wrong.
    private static ScenarioRun? TheRunStarted(
        ScenarioFile scenario, ScenarioModules modules, RunFolder folder, TimeProvider time, JobScheduler jobs,
        RunCommandLine line, TextWriter error)
    {
        try
        {
            return ScenarioRun.Start(
                scenario, modules.Catalog, folder, time, jobs, line.Options.WritesTrace,
                line.Options.CapturesHitches, line.KeepsSnapshot, line.Watches, line.From,
                loadFrom: line.LoadFrom, codeLoadNanoseconds: modules.LoadNanoseconds,
                hashedCode: modules.Hashed);
        }
        catch (IOException cannotReadTheSave)
        {
            error.WriteLine($"Cannot load '{line.LoadFrom}': {cannotReadTheSave.Message}");
        }
        catch (ByteFormatException notASave)
        {
            error.WriteLine($"Cannot load '{line.LoadFrom}': {notASave.Message}");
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

    // The options econ run alone takes, taken here, and the ones it shares with econ sweep taken by
    // RunOptions, as the sweep takes its own seed range (SweepCommand.TheCommandLine).
    private static bool TheCommandLine(string[] options, out RunCommandLine line)
    {
        var shared = new RunOptions();
        var peers = default(int?);
        var keepsSnapshot = false;
        var watches = new List<StateQuery>();
        var from = 0L;
        var loadFrom = default(string);
        var saveTo = default(string);
        var rest = options.AsSpan();
        while (rest.Length > 0)
        {
            var took = TheOptionAtTheFront(
                rest, shared, watches, ref peers, ref keepsSnapshot, ref from, ref loadFrom, ref saveTo);
            if (took == 0)
            {
                line = new RunCommandLine(shared, keepsSnapshot, watches, from, peers, loadFrom, saveTo);
                return false;
            }

            rest = rest[took..];
        }

        line = new RunCommandLine(shared, keepsSnapshot, watches, from, peers, loadFrom, saveTo);
        return shared.Scenario.Length > 0;
    }

    // How many words of the line the option at its front takes, and none where it is not one econ run knows:
    // an option the verb shares with econ sweep is taken by RunOptions itself.
    private static int TheOptionAtTheFront(
        ReadOnlySpan<string> rest, RunOptions shared, List<StateQuery> watches, ref int? peers,
        ref bool keepsSnapshot, ref long from, ref string? loadFrom, ref string? saveTo)
    {
        switch (rest)
        {
            case ["--peers", var count, ..] when APeerCount(count, out var asked):
                peers = asked;
                return 2;
            case ["--snapshot", ..]:
                keepsSnapshot = true;
                return 1;

            // A watch that is not a query falls through to the usage line, as every other option
            // whose value is not what it takes does (questions.md, A6).
            case ["--watch", var watched, ..]
                when StateQuery.ReasonItIsNotAQuery(watched, out var query) is null:
                watches.Add(query);
                return 2;
            case ["--from", var index, ..] when IsACount(index, out from):
                return 2;
            case ["--load", var save, ..]:
                loadFrom = save;
                return 2;
            case ["--save", var file, ..]:
                saveTo = file;
                return 2;
            default:
                return shared.Take(rest);
        }
    }

    private static bool APeerCount(string text, out int count) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count);

    private static bool IsACount(string text, out long count) =>
        long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count);

    private sealed record RunCommandLine(
        RunOptions Options, bool KeepsSnapshot, IReadOnlyList<StateQuery> Watches, long From, int? Peers,
        string? LoadFrom, string? SaveTo);
}
