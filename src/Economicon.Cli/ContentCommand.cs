// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// <c>econ content</c>: loads a set of packs through the public loading API a game uses and shows what it
/// found - the packs in load order with the reason for each place, the answer for one path over that order,
/// the rules its defs carry as they compiled, and every fault with its pack, file and line. This is how an
/// agent looks at content without a game (.claude/rules/visibility.md).
/// </summary>
internal static partial class ContentCommand
{
    /// <summary>
    /// Runs one <c>econ content</c> command line. <paramref name="defTypes"/> are the def types the packs'
    /// defs are checked against, or null when none were handed in: without them nothing says what fields a
    /// def has, so stage (b) is reported as not run rather than reporting every def of every pack as one of a
    /// type nobody registered. <paramref name="modules"/> are the modules of the host running the verb, which
    /// are one of the three parts of the fingerprint it prints.
    /// </summary>
    public static int Run(
        string[] options,
        TextWriter output,
        TextWriter error,
        DefTypeRegistry? defTypes = null,
        IReadOnlyList<FingerprintedModule>? modules = null)
    {
        if (ContentOptions.Parse(options) is not { } asked)
        {
            return Usage(error, options);
        }

        PackSet packs;
        try
        {
            packs = PackSet.Open(asked.Sources, asked.Game, asked.PlayerOrder);
        }
        catch (ArgumentException notARearrangement)
        {
            // A player order that is not a rearrangement of the packs being loaded is a mistake in what was
            // asked for, not a fault of any pack (goal.md, *Load order*).
            error.WriteLine(notARearrangement.Message);
            return Usage(error, options);
        }
        catch (IOException cannotRead)
        {
            return AnEngineError(error, cannotRead.Message);
        }
        catch (UnauthorizedAccessException cannotRead)
        {
            return AnEngineError(error, cannotRead.Message);
        }

        using (packs)
        {
            // Stage (b) only where the def types are known, and not for the layered answer for one path,
            // which is about the files of a pack set and says nothing about its defs.
            // The values a rule may name are a game's modules' to register, and this verb runs no game, so
            // the catalogue it hands in is empty: a pack whose rules name only their own def's fields loads,
            // and a modifier or an effect is reported as naming a value nothing registered (goal.md, Risks).
            var load = defTypes is not null && asked.Verb != ContentVerb.File
                ? ContentLoad.Of(packs, defTypes, new RuleValueCatalogue([]))
                : null;

            if (ReasonItCouldNotWrite(asked, packs, load, defTypes, out var wrote) is { } why)
            {
                return AnEngineError(error, why);
            }

            return Reported(
                asked, Report(asked, packs, load, defTypes, wrote, modules ?? []), output, error);
        }
    }

    /// <summary>Writes what the run found, as JSON or as text, and says how the run ended.</summary>
    private static int Reported(
        ContentOptions asked, ContentReport report, TextWriter output, TextWriter error)
    {
        if (asked.Json)
        {
            output.WriteLine(JsonSerializer.Serialize(report, EconJsonContext.Default.ContentReport));
        }
        else
        {
            WriteText(report, output);
        }

        if (asked.Verb == ContentVerb.Def && report.Ok && report.Def is null)
        {
            return NoDefOfThatName(error, asked.Id!.Value, report.DefsChecked);
        }

        return report.Ok ? ExitCode.Ok : ExitCode.ContentFaults;
    }

    private static ContentReport Report(
        ContentOptions asked,
        PackSet packs,
        ContentLoad? load,
        DefTypeRegistry? defTypes,
        ContentWritten? wrote,
        IReadOnlyList<FingerprintedModule> modules) => new()
        {
            Ok = load?.Ok ?? packs.Ok,
            GameVersion = asked.Game?.ToString(),
            GameVersionsChecked = asked.Game is not null,
            DefsChecked = load?.DefsChecked ?? false,
            Packs = asked.Verb == ContentVerb.Validate ? Listed(packs.Packs, asked) : null,

            // A pack set with a fault has no load order, so there is no layered view to answer over either.
            File = asked.Verb == ContentVerb.File && packs.Ok ? Answered(asked, packs) : null,
            Rules = asked.Verb == ContentVerb.Rules ? Listed(load?.Rules, asked) : null,

            // A def nobody loaded is left out rather than reported as an empty one, and the run exits with the
            // verb's own code for a name it could not find.
            Def = asked.Verb == ContentVerb.Def ? Printed(asked, load, defTypes, asked.Id!.Value) : null,
            Ids = IdsOf(asked, load),
            Written = wrote,
            Fingerprint = Fingerprinted(asked, packs, load, defTypes, modules),
            Errors = Reported(load?.Errors ?? packs.Errors, asked),
        };

    /// <summary>
    /// A page of the compiled rules. <paramref name="rules"/> is null where nothing said what fields a def
    /// has, so no rule could be compiled; the run says that in <see cref="ContentReport.DefsChecked"/>.
    /// </summary>
    private static RuleListing Listed(CompiledRules? rules, ContentOptions asked)
    {
        var total = rules?.Count ?? 0;
        var shown = ImmutableArray.CreateBuilder<RuleListed>();
        for (var at = asked.Skipped; at < total && shown.Count < asked.Limit; at++)
        {
            shown.Add(ListedAt(rules!, at));
        }

        return new RuleListing(total, asked.Skipped, asked.Limit, shown.DrainToImmutable());
    }

    /// <summary>
    /// The rule at one place in the whole list: the formulas and conditions, then the modifiers, then the
    /// effects, each in the order its def and field were read. Only the page asked for is printed, because
    /// printing a compiled rule builds its text (<see cref="RulePrinter"/>) and a pack set may hold
    /// thousands of them.
    /// </summary>
    private static RuleListed ListedAt(CompiledRules rules, int at)
    {
        if (at < rules.Rules.Length)
        {
            var rule = rules.Rules[at];
            return Listed(rule.Def, rule.Field, rule.Kind, rule.Where, RulePrinter.ToJson(rule.Rule));
        }

        var past = at - rules.Rules.Length;
        if (past < rules.Modifiers.Length)
        {
            var modifier = rules.Modifiers[past];
            return Listed(
                modifier.Def,
                modifier.Field,
                RuleFieldKind.Modifier,
                modifier.Where,
                RulePrinter.ToJson(modifier.Modifier));
        }

        var effect = rules.Effects[past - rules.Modifiers.Length];
        return Listed(
            effect.Def, effect.Field, RuleFieldKind.Effect, effect.Where, RulePrinter.ToJson(effect.Effect));
    }

    private static RuleListed Listed(
        NamespacedId def, string field, RuleFieldKind kind, RulePosition where, string compiled) =>
        new(def.ToString(), field, NameOf(kind), where.Pack, where.File, where.Line, where.Column, compiled);

    /// <summary>The word a content file writes for a kind of rule, which a tool reading this output matches on.</summary>
    private static string NameOf(RuleFieldKind kind) => kind switch
    {
        RuleFieldKind.Formula => "formula",
        RuleFieldKind.Condition => "condition",
        RuleFieldKind.Modifier => "modifier",
        _ => "effect",
    };

    private static PackListing Listed(ImmutableArray<OrderedPack> packs, ContentOptions asked)
    {
        var shown = ImmutableArray.CreateBuilder<PackListed>();
        for (var at = asked.Skipped; at < packs.Length && shown.Count < asked.Limit; at++)
        {
            var pack = packs[at];
            shown.Add(new PackListed(
                pack.Manifest.Id,
                pack.Manifest.Version.ToString(),
                [.. pack.Manifest.Dependencies.Select(
                    each => new DependencyListed(each.Id, each.Versions?.ToString()))],
                NameOf(pack.Reason),
                pack.Reason == PackOrderReason.FollowsDependency ? pack.Follows : null,
                pack.Manifest.CarriesCode));
        }

        return new PackListing(packs.Length, asked.Skipped, asked.Limit, shown.DrainToImmutable());
    }

    private static FaultListing Reported(ImmutableArray<ContentError> faults, ContentOptions asked)
    {
        var shown = ImmutableArray.CreateBuilder<ContentError>();
        for (var at = asked.Skipped; at < faults.Length && shown.Count < asked.Limit; at++)
        {
            shown.Add(faults[at]);
        }

        return new FaultListing(faults.Length, asked.Skipped, asked.Limit, shown.DrainToImmutable());
    }

    private static LayeredFileAnswer Answered(ContentOptions asked, PackSet packs)
    {
        var found = packs.Lookup.Find(asked.Path);
        return new LayeredFileAnswer(
            asked.Path, found.Ok, found.File?.Pack.Pack, found.Ok ? found.Overrides : []);
    }

    /// <summary>The name a pack's place is reported under, which a tool reading this output matches on.</summary>
    private static string NameOf(PackOrderReason reason) => reason switch
    {
        PackOrderReason.FollowsDependency => "follows-dependency",
        PackOrderReason.IdTieBreak => "id-tie-break",
        PackOrderReason.PlayerOrder => "player-order",
        _ => "none",
    };

    private static void WriteText(ContentReport report, TextWriter output)
    {
        if (report.Packs is { } packs)
        {
            output.WriteLine(Counted(packs.Total, "pack", packs.Skipped, packs.Shown.Length) + " in load order");
            for (var at = 0; at < packs.Shown.Length; at++)
            {
                output.WriteLine($"  {packs.Skipped + at + 1} {OneLineOf(packs.Shown[at])}");
            }

            output.WriteLine(report.GameVersion is { } version
                ? $"game versions: checked against {version}"
                : "game versions: not checked, no game version was given");
            output.WriteLine(report.DefsChecked
                ? "defs: read and checked against the def types this run knows"
                : "defs: not checked, no def types reached this run");
            output.WriteLine(OneLineOf(report));
        }

        if (report.File is { } file)
        {
            output.WriteLine(OneLineOf(file));
        }

        if (report.Def is { } def)
        {
            WriteDef(def, output);
        }

        if (report.Rules is { } rules)
        {
            WriteRules(rules, report.DefsChecked, output);
        }

        if (report.Ids is { } ids)
        {
            WriteIds(ids, report.DefsChecked, output);
        }

        if (report.Written is { } wrote)
        {
            WriteWritten(wrote, output);
        }

        WriteFaults(report.Errors, output);
    }

    /// <summary>
    /// The rules as one line each: what carries it, what kind it is and where it was written. What it
    /// compiled to is in the <c>--json</c> output, which is what a tool and an agent read.
    /// </summary>
    private static void WriteRules(RuleListing rules, bool defsChecked, TextWriter output)
    {
        if (!defsChecked)
        {
            output.WriteLine("rules: not compiled, no def types reached this run");
            return;
        }

        output.WriteLine(Counted(rules.Total, "rule", rules.Skipped, rules.Shown.Length));
        foreach (var rule in rules.Shown)
        {
            output.WriteLine(FormattableString.Invariant(
                $"  {rule.Def} {rule.Field} {rule.Kind} at {rule.Pack} {rule.File}:{rule.Line}:{rule.Column}"));
        }
    }

    private static void WriteFaults(FaultListing faults, TextWriter output)
    {
        if (faults.Total == 0)
        {
            output.WriteLine("no faults");
            return;
        }

        output.WriteLine(Counted(faults.Total, "fault", faults.Skipped, faults.Shown.Length));
        foreach (var fault in faults.Shown)
        {
            output.WriteLine($"  {ContentError.NameOf(fault.Stage)} {fault}");
        }
    }

    private static string OneLineOf(PackListed pack)
    {
        var place = pack.Follows is { } follows ? $"{pack.Reason} {follows}" : pack.Reason;
        var needs = pack.Dependencies.IsEmpty ? "-" : string.Join(",", pack.Dependencies.Select(OneWordFor));
        return $"{pack.Id} {pack.Version} {place} code:{(pack.CarriesCode ? "yes" : "no")} needs:{needs}";
    }

    /// <summary>
    /// One dependency on the pack's line: its ID alone when the manifest asked for no versions of it, and
    /// the ID with its range after an <c>@</c> when it did. A pack ID cannot hold an <c>@</c>
    /// (<see cref="Economicon.Core.NamespacedId.ReasonItIsNotAPackId"/>), so the two parts stay apart.
    /// </summary>
    private static string OneWordFor(DependencyListed dependency) =>
        dependency.Versions is { } versions ? $"{dependency.Id}@{versions}" : dependency.Id;

    private static string OneLineOf(LayeredFileAnswer file) => file.Found
        ? $"{file.Path}: {file.Pack}{(file.Overrides.IsEmpty ? string.Empty : $", over {string.Join(",", file.Overrides)}")}"
        : $"{file.Path}: in no pack of the load order";

    // Bounded output says what it holds in all and which part of it this is (.claude/rules/visibility.md).
    private static string Counted(int total, string thing, int skipped, int shown)
    {
        var counted = FormattableString.Invariant($"{total} {thing}{(total == 1 ? string.Empty : "s")}");
        if (shown == total)
        {
            return counted;
        }

        // Paged past the end of the list: saying "showing 201 to 200" would be a line nobody can read.
        return shown == 0
            ? counted + FormattableString.Invariant($" (none shown, {skipped} passed over)")
            : counted + FormattableString.Invariant($" (showing {skipped + 1} to {skipped + shown})");
    }

    private static int Usage(TextWriter error, string[] options)
    {
        error.WriteLine(
            "Usage: econ content validate <pack>... [--json] [--game <version>] "
            + "[--player-order <id,id,...>] [--limit <n>] [--skip <n>]");
        error.WriteLine("       econ content file --path <path> <pack>... [the same options]");
        error.WriteLine("       econ content rules <pack>... [the same options]");
        error.WriteLine("       econ content def --id <pack:name> <pack>... [the same options]");
        error.WriteLine("       econ content ids <pack>... [the same options]");
        error.WriteLine("       econ content write --out <folder> <pack>... [the same options]");
        error.WriteLine($"Got: econ content {string.Join(' ', options)}");

        // A pack's own kind and the game's version are things only the caller knows: the engine has no game
        // version of its own, and without one no pack's compatible game versions are checked.
        error.WriteLine(
            "A pack is a folder or a zip archive. --game <version> is the version of the game that is "
            + "running, as major.minor.patch; without it the compatible-game-version check is not run. "
            + "--player-order must name every pack exactly once and replaces the pack ID tie-break.");
        error.WriteLine(FormattableString.Invariant(
            $"--limit is at least 1 and {ContentOptions.DefaultLimit} by default; --skip pages through whichever list the verb prints."));
        error.WriteLine(
            "--out <folder> is where write puts the packs it writes, one folder per pack of the load; it is "
            + "made if it does not exist, and a file already there under a pack's name is overwritten.");
        error.WriteLine(
            "Exit codes: 0 no faults, 1 content faults, 2 usage error, 3 engine error, 4 no def of that name.");
        return ExitCode.UsageError;
    }

    private static int AnEngineError(TextWriter error, string message)
    {
        error.WriteLine(message);
        return ExitCode.EngineError;
    }
}
