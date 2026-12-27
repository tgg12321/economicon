// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// Every verb <c>econ</c> has, in one table. <see cref="Program"/> looks a verb up here to run it and
/// <see cref="HelpCommand"/> prints the same entries, so a verb the binary runs and a verb help names are
/// the same list by construction - the mistake a help text kept beside the dispatch makes is not available
/// (progress.md, T4; git's own <c>commands[]</c> is read the same two ways).
/// </summary>
internal static partial class Verbs
{
    // Said by every verb that writes a report a tool reads, so the four codes mean one thing across them.
    private const string NothingWasWrong = "the verb did what it was asked";

    private const string TheCommandLineWasWrong =
        "a usage error: an unknown option, or a file, module or selector the verb cannot take";

    // The three groups are declared in three files of this partial class, so the order their initializers
    // run in is the order the compiler was handed the files. A static constructor runs after all of them.
    static Verbs() =>
        All =
        [
            .. TheVerbsThatAnswerAboutTheEngine
                .Concat(TheVerbsThatRunAWorld)
                .Concat(TheVerbsThatReadWhatARunLeft)
                .OrderBy(static verb => verb.Name, StringComparer.Ordinal),
        ];

    /// <summary>
    /// Every verb, in ordinal order of its name. The order is what help prints and what an unknown verb is
    /// answered with, so it is the same on every machine and in every culture. The three groups it is built
    /// from live one per file and are sorted here, so a verb cannot land in the wrong place by hand.
    /// </summary>
    public static IReadOnlyList<CommandVerb> All { get; }

    private static IReadOnlyList<CommandVerb> TheVerbsThatAnswerAboutTheEngine { get; } =
    [
        new(
            "audio",
            "Loads a set of content packs' sounds, music and buses through the API a game uses, plays the "
                + "sounds and tracks named, and says what is playing: every voice with its sound, its bus, "
                + "its volume, its pitch and whether it loops, every bus with its volume and mute, and every "
                + "sound that was turned away with the reason. No audio device is opened unless --device asks for one.",
            "<pack>...",
            [
                VerbOption.Alone("--json", "Print what is playing as JSON instead of as text."),
                new("--play", "pack:name", "Start this sound playing; named more than once, each in turn."),
                new("--music", "pack:name", "Start this music track; a second one cross-fades from the first."),
                new("--render", "frames", "Mix this many frames before answering, so a decoder's work shows."),
                new("--voices", "count", "How many sounds the mixer plays at once, 64 by default."),
                new("--device", "[backend]", "Play the mix on the machine's own device; name \"dummy\" for a silent one."),
                new("--from", "n", "Which refusal the printed page of them starts at."),
                new("--limit", "n", "How many refusals to print before the total."),
            ],
            [
                VerbExit.Ok("the packs loaded and what is playing was printed"),
                new(ExitCode.ContentFaults, "a pack has a fault; nothing was played and nothing was printed"),
                VerbExit.UsageError(TheCommandLineWasWrong),
                VerbExit.EngineError("a pack could not be read at all"),
            ],
            (options, host) => AudioCommand.Run(options, host.Output, host.Error, host.Catalog.DefTypes())),
        new(
            "content",
            "Loads a set of content packs through the API a game uses and shows what it found: the load "
                + "order, the code the packs carry, where one path comes from, the rules the defs carry, one "
                + "def as it was loaded, every def ID, and every fault with its place; or writes the editor "
                + "schema of every kind of content it knows.",
            "validate|code|file|rules|def|ids|schema|write <pack>... (or: schema <folder>)",
            [
                VerbOption.Alone("--json", "Print the report as JSON instead of as text."),
                new("--path", "path", "The path 'file' answers for, over the set's load order."),
                new("--id", "pack:name", "The def 'def' answers for, as it stands after the whole set loaded."),
                new("--out", "folder", "Where 'write' writes the canonical packs."),
                new("--game", "version", "The version of the game that is running, as major.minor.patch."),
                new("--player-order", "id,id,...", "Every pack exactly once, replacing the pack ID tie-break."),
                new("--limit", "n", "How many entries of a list to print before the total."),
                new("--skip", "n", "How many entries of that list to pass over first."),
            ],
            [
                VerbExit.Ok("the packs loaded with no fault, or the schemas were written"),
                new(ExitCode.ContentFaults, "a pack has a fault, reported with its pack, file and line"),
                VerbExit.UsageError(TheCommandLineWasWrong),
                VerbExit.EngineError("a pack could not be read at all, or the schemas could not be written"),
                new(ExitCode.NothingOfThatName, "'def' was asked for an ID the loaded set has no def of"),
            ],
            (options, host) => ContentCommand.Run(
                options, host.Output, host.Error, host.Catalog.OneOfEach(), host.Catalog.IdsWithVersions)),
        new(
            "help",
            "Lists every verb this binary has with its options and exit codes, and the file formats it reads "
                + "and writes with their format versions.",
            Takes: null,
            [VerbOption.Alone("--json", "Print the list as JSON instead of as text.")],
            [
                VerbExit.Ok(NothingWasWrong),
                VerbExit.UsageError(TheCommandLineWasWrong),
            ],
            (options, host) => HelpCommand.Run(options, host.Output, host.Error)),
        new(
            "info",
            "Says which engine this binary is, which contract version it speaks and what it would run on. "
                + "With --gpu it answers for the graphics driver instead: it creates a graphics device the "
                + "way a game does, with no window, and says which driver it asked for, which one the device "
                + "runs on, every driver it fell back over with the reason that one failed, and the drivers "
                + "this system offers.",
            Takes: null,
            [
                VerbOption.Alone("--json", "Print the description as JSON instead of as text."),
                VerbOption.Alone(
                    "--gpu",
                    "Create a graphics device and report how this machine reached it, instead of describing the build."),
                new(
                    "--driver",
                    "name",
                    "The driver --gpu asks for first, as a player's choice is asked for: it falls back to "
                        + "the drivers behind it."),
            ],
            [
                VerbExit.Ok(NothingWasWrong),
                VerbExit.UsageError(TheCommandLineWasWrong),
                VerbExit.EngineError(
                    "--gpu: SDL could not start, or no driver tried would give a graphics device"),
            ],
            (options, host) => InfoCommand.Run(options, host.Output, host.Error)),
        new(
            "settings",
            "Lists the player settings this binary declares with everything they were declared with, reads "
                + "one, changes one and puts one back to its default, over the player's own settings file. "
                + "It opens no window, so the settings a window is needed for - which screen the game runs "
                + "on - are not among them, and whatever the file holds for them is left as it stands.",
            SettingsOptions.TheThingsItDoes,
            [
                new("--folder", "path", "The folder the settings file is in: a folder of the caller's own."),
                new("--game", "name", "The game whose per-user folder on this system holds it, instead of --folder."),
                new("--id", "pack:name", "The setting 'read', 'set' and 'reset' work on."),
                new("--value", "value", "What 'set' sets it to: a whole number, or a choice's option."),
                VerbOption.Alone("--json", "Print the answer as JSON instead of as text."),
            ],
            [
                VerbExit.Ok(NothingWasWrong),
                VerbExit.UsageError(
                    TheCommandLineWasWrong + ", or a value the setting cannot take: outside its range, no "
                    + "option of its choice, or no whole number"),
                VerbExit.EngineError("the settings file could not be read or written"),
                new(ExitCode.NothingOfThatName, "nothing this binary declares has the ID that was asked for"),
            ],
            (options, host) => SettingsCommand.Run(options, host.Output, host.Error)),
        new(
            "new-game",
            "Writes a new game on this engine into a folder of its own: its solution, its build and package "
                + "settings, the game, program and test projects that reference the engine beside it, and a "
                + "README that says how to build and run it. The folder has to be empty or not there "
                + "yet, and outside the engine's own checkout, because a game sits beside that "
                + "checkout and finds it by walking up.",
            "<folder>",
            [VerbOption.Alone("--json", "Print what was written as JSON instead of as text.")],
            [
                VerbExit.Ok("the game was written and every file it holds was printed"),
                VerbExit.UsageError(
                    TheCommandLineWasWrong + ", or a folder that already holds files, is a file, or is "
                    + "inside the engine's own checkout, in which case nothing at all is written"),
                VerbExit.EngineError("the folder or one of its files could not be written"),
            ],
            (options, host) => NewGameCommand.Run(options, host.Output, host.Error)),
        new(
            "rules",
            "Prints what this build makes of the engine's generated sample rules, compiled and evaluated by "
                + "the binary that prints them.",
            "samples",
            [VerbOption.Alone("--json", "Print the samples as JSON instead of as text.")],
            [
                VerbExit.Ok(NothingWasWrong),
                VerbExit.UsageError(TheCommandLineWasWrong),
            ],
            (options, host) => RulesCommand.Run(options, host.Output, host.Error)),
    ];
}
