// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;
using Economicon.Content;
using Economicon.Mods;
using Economicon.Sim;
using Economicon.UI;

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
    /// Runs one <c>econ content</c> command line. <paramref name="hostModules"/> are the modules of the host
    /// running the verb: their def types are what the packs' defs are checked against and their rule values
    /// what those defs' rules may name, and the packs' own code brings its modules in beside them. A host
    /// that names none registers no def type, so stage (b) is reported as not run rather than reporting every
    /// def of every pack as one of a type nobody registered. <paramref name="modules"/> are the same host's
    /// modules with their versions, which are one of the three parts of the fingerprint it prints.
    /// </summary>
    public static int Run(
        string[] options,
        TextWriter output,
        TextWriter error,
        IReadOnlyList<IModule>? hostModules = null,
        IReadOnlyList<FingerprintedModule>? modules = null)
    {
        if (ContentOptions.Parse(options) is not { } asked)
        {
            return Usage(error, options);
        }

        // What a def file may hold comes from the def types alone, so schema opens no pack: it writes the
        // schema of every def type this run knows and reads nothing. No pack is read, so no pack's code
        // brings a def type to it either.
        return asked.Verb == ContentVerb.Schema
            ? WriteSchemas(asked, output, error, ModuleDefTypes.Of([.. hostModules ?? []]))
            : ReadPacks(asked, options, output, error, hostModules ?? [], modules ?? []);
    }

    private static int ReadPacks(
        ContentOptions asked, string[] options, TextWriter output, TextWriter error,
        IReadOnlyList<IModule> hostModules, IReadOnlyList<FingerprintedModule> modules)
    {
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
            return Read(asked, packs, output, error, hostModules, modules);
        }
    }

    // What the verb answers over a pack set that opened: the stages it needs run, and the report written.
    private static int Read(
        ContentOptions asked, PackSet packs, TextWriter output, TextWriter error,
        IReadOnlyList<IModule> hostModules, IReadOnlyList<FingerprintedModule> modules)
    {
        // The host's modules and the ones the packs' own code brings, which is where a pack that carries a
        // mod gets its def types from: a modder checking their own pack has the mod in no catalog, and a run
        // over the same packs reads them against exactly this list (NamedPacks).
        var with = ModulesOf(hostModules, modules, packs, asked.Verb);
        var defTypes = ModuleDefTypes.Of([.. with.Modules]);

        // The values a rule may name come from the same modules the def types do.
        var load = TheDefsOf(asked, packs, defTypes, ModuleRuleValues.Of([.. with.Modules]));

        var code = TheCodeOf(asked, packs, load, with.Loaded);

        return ReasonItCouldNotWrite(asked, packs, load, defTypes, out var wrote) is { } why
            ? AnEngineError(error, why)
            : Reported(asked, Report(asked, packs, load, code, defTypes, wrote, with.Fingerprinted), output, error);
    }

    /// <summary>
    /// Stage (b), the defs of the set, loaded and checked, or null where the def types are not known and for
    /// the layered answer for one path, which is about the files of a pack set and says nothing about its
    /// defs. The values a rule may name come from the same modules the def types do: a verb handed none
    /// checks the packs' rules against an empty catalogue, so a pack whose rules name only their own def's
    /// fields loads and one naming a value is reported as naming a value nothing registered.
    /// </summary>
    private static ContentLoad? TheDefsOf(
        ContentOptions asked, PackSet packs, DefTypeRegistry? defTypes, RuleValueCatalogue? values)
    {
        if (defTypes is not { Count: > 0 } || asked.Verb is ContentVerb.File or ContentVerb.Code)
        {
            return null;
        }

        // The screens of the set are read against the widget kinds the engine registers and the view models
        // it knows of: a verb reading content runs no game, so a kind or a view model a pack's own code
        // registers is not among them yet (work/m5-layout-files/plan.json, T7).
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());

        // The look of the set is read for the same reason: every colour, size and choice a style file wrote
        // as text is checked here, so a pack whose style names a value the engine has not is reported with
        // the line it was written on rather than loading and drawing whatever the renderer makes of it
        // (work/m5-devtools-console/progress.md, T8).
        var themes = new ThemeLibrary();
        return ContentLoad.Of(
            packs,
            defTypes,
            values ?? new RuleValueCatalogue([]),
            WorldSettingsDef.Check,
            themes.Load,
            TheSoundCheck(packs),
            screens.Load);
    }

    /// <summary>
    /// The code the set's packs carry, loaded, or null for a verb that asks about none of it. These are the
    /// two verbs that load a pack's code and the only place this tool does. A set with a fault has no load
    /// order, so there is nothing to load the code of either. validate loads it for the fingerprint alone,
    /// and so only where one is taken: the number it prints has to be the number a run over these packs
    /// takes, and that covers the bytes every assembly was loaded from (progress.md, T6).
    /// </summary>
    private static LoadedCode? TheCodeOf(
        ContentOptions asked, PackSet packs, ContentLoad? load, LoadedCode? loaded) =>
        asked.Verb switch
        {
            ContentVerb.Code when packs.Ok => loaded ?? LoadedCode.Of(packs),
            ContentVerb.Validate when load is { Ok: true } => loaded ?? LoadedCode.Of(packs),
            _ => null,
        };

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
        LoadedCode? code,
        DefTypeRegistry defTypes,
        ContentWritten? wrote,
        IReadOnlyList<FingerprintedModule> modules) => new()
        {
            Ok = Ok(packs, load, code),
            GameVersion = asked.Game?.ToString(),
            GameVersionsChecked = asked.Game is not null,
            DefsChecked = load?.DefsChecked ?? false,
            Packs = asked.Verb == ContentVerb.Validate
                ? PackListing.Of(packs.Packs, asked.Skipped, asked.Limit)
                : null,

            // Only the code verb lists it: validate loads the code for its fingerprint and says what a run
            // would be made with, and the listing of what became of each assembly is the other verb's answer.
            Code = asked.Verb == ContentVerb.Code ? Listed(code, asked) : null,

            // A pack set with a fault has no load order, so there is no layered view to answer over either.
            File = asked.Verb == ContentVerb.File && packs.Ok ? Answered(asked, packs) : null,
            Rules = asked.Verb == ContentVerb.Rules ? Listed(load?.Rules, asked) : null,

            // A def nobody loaded is left out rather than reported as an empty one, and the run exits with the
            // verb's own code for a name it could not find.
            Def = asked.Verb == ContentVerb.Def ? Printed(asked, load, defTypes, asked.Id!.Value) : null,
            EngineDefs = asked.Verb == ContentVerb.Validate ? EngineDefsOf(asked, load, defTypes) : null,
            Presentation = asked.Verb == ContentVerb.Validate ? PresentationOf(asked, load) : null,
            Ids = IdsOf(asked, load),
            Written = wrote,
            Fingerprint = Fingerprinted(asked, packs, load, code, defTypes, modules),
            Errors = Reported(Faults(packs, load, code), asked),
        };

    /// <summary>Whether the run found nothing wrong: every stage it ran had no fault.</summary>
    private static bool Ok(PackSet packs, ContentLoad? load, LoadedCode? code) =>
        (load?.Ok ?? packs.Ok) && (code?.Ok ?? true);

    /// <summary>
    /// The faults the run reports. A pack whose code could not be loaded is a fault of the pack set like any
    /// other, reported after the reading and ordering faults, which come first because with one of those no
    /// code was loaded at all.
    /// </summary>
    private static ImmutableArray<ContentError> Faults(PackSet packs, ContentLoad? load, LoadedCode? code) =>
        code is { Ok: false } ? code.Errors : load?.Errors ?? packs.Errors;

    private static FaultListing Reported(ImmutableArray<ContentError> faults, ContentOptions asked) =>
        FaultListing.Of(faults, asked.Skipped, asked.Limit);

    private static LayeredFileAnswer Answered(ContentOptions asked, PackSet packs)
    {
        var found = packs.Lookup.Find(asked.Path);
        return new LayeredFileAnswer(
            asked.Path, found.Ok, found.File?.Pack.Pack, found.Ok ? found.Overrides : []);
    }

    private static void WriteText(ContentReport report, TextWriter output)
    {
        if (report.Packs is { } packs)
        {
            output.WriteLine(Counted.Line(packs.Total, "pack", packs.Skipped, packs.Shown.Length) + " in load order");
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
        WriteDetails(report, output);
        WriteFaults(report.Errors, output);
    }

    private static void WriteDetails(ContentReport report, TextWriter output)
    {
        if (report.EngineDefs is { } engineDefs)
        {
            WriteEngineDefs(engineDefs, report.DefsChecked, output);
        }
        if (report.Code is { } code)
        {
            WriteCode(code, output);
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

        if (report.Presentation is { } presentation)
        {
            WritePresentation(presentation, report.DefsChecked, output);
        }

        if (report.Ids is { } ids)
        {
            WriteIds(ids, report.DefsChecked, output);
        }

        if (report.Written is { } wrote)
        {
            WriteWritten(wrote, output);
        }
    }

    private static void WriteFaults(FaultListing faults, TextWriter output)
    {
        if (faults.Total == 0)
        {
            output.WriteLine("no faults");
            return;
        }

        output.WriteLine(Counted.Line(faults.Total, "fault", faults.Skipped, faults.Shown.Length));
        foreach (var fault in faults.Shown)
        {
            output.WriteLine($"  {ContentError.NameOf(fault.Stage)} {fault}");
        }
    }

    private static string OneLineOf(PackListed pack)
    {
        var place = pack.Follows is { } follows ? $"{pack.Reason} {follows}" : pack.Reason;
        var needs = pack.Dependencies.IsEmpty ? "-" : string.Join(",", pack.Dependencies.Select(OneWordFor));
        var code = pack.CarriesCode ? OneWordFor(pack.Assemblies) : "no";
        return $"{pack.Id} {pack.Version} {place} code:{code} needs:{needs}";
    }

    // One assembly on the pack's line: its path and the half of the engine it runs in, written the way a
    // dependency's range is, after an '@'. A path may itself hold an '@', so what reads this takes the half
    // from the last one; the JSON form keeps the two apart and is what a tool should read.
    private static string OneWordFor(AssemblyListed assembly) => $"{assembly.Path}@{assembly.Runs}";

    // The assemblies on the pack's line: the ones the page holds, then a "+n" for the ones it does not name,
    // so a manifest naming a hundred of them cannot run the line off the screen. Every named one holds an
    // '@', so nothing that reads this line can take the tail for one of them.
    private static string OneWordFor(AssemblyListing assemblies)
    {
        var named = assemblies.Shown.Select(OneWordFor);
        var rest = assemblies.Total - assemblies.Shown.Length;
        return string.Join(",", rest == 0 ? named : named.Append(FormattableString.Invariant($"+{rest}")));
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

    private static int Usage(TextWriter error, string[] options)
    {
        error.WriteLine(
            "Usage: econ content validate <pack>... [--json] [--game <version>] "
            + "[--player-order <id,id,...>] [--limit <n>] [--skip <n>]");
        error.WriteLine("       econ content file --path <path> <pack>... [the same options]");
        error.WriteLine("       econ content code <pack>... [the same options]");
        error.WriteLine("       econ content rules <pack>... [the same options]");
        error.WriteLine("       econ content def --id <pack:name> <pack>... [the same options]");
        error.WriteLine("       econ content ids <pack>... [the same options]");
        error.WriteLine("       econ content fingerprint <pack>... [the same options as validate]");
        error.WriteLine("       econ content schema <folder> [--json] [--limit <n>] [--skip <n>]");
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
            "schema takes one folder and reads no pack: it writes the JSON Schema of every def type this "
            + "run knows into it, one file each, plus one for a whole def file. The folder is made if it is "
            + "not there, a file of the same name is replaced, and nothing else in it is touched.");
        error.WriteLine(
            "--out <folder> is where write puts the packs it writes, one folder per pack of the load; it is "
            + "made if it does not exist, and a file already there under a pack's name is overwritten.");
        error.WriteLine(
            "code loads the simulation assemblies the packs carry and lists them with their tier, which is "
            + "what a game shows a player before that code runs; it is the one verb that loads pack code, "
            + "and it leaves presentation assemblies unread.");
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
