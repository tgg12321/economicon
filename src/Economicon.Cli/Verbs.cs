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

    /// <summary>
    /// Every verb, in ordinal order of its name. The order is what help prints and what an unknown verb is
    /// answered with, so it is the same on every machine and in every culture.
    /// </summary>
    public static IReadOnlyList<CommandVerb> All { get; } =
    [
        new(
            "bench",
            "Measures one suite of benchmark scenarios, judges each against the baseline stored for this "
                + "machine, and reports the numbers.",
            "<suite>",
            [
                VerbOption.Alone("--json", "Print the report as JSON instead of as text."),
                VerbOption.Alone("--record", "Write this pass's numbers as the stored baseline for this machine."),
                new("--baselines", "file", "Read and write the baselines in this file instead of the default one."),
                new("--against", "commit", "Build that commit and judge this build against it over pairs of runs."),
                new("--pictures", "folder", "Write the pictures each scenario draws of its pass into this folder."),
                new("--only", "scenario", "Run only this full scenario name; repeat to select several scenarios."),
            ],
            [
                VerbExit.Ok("every scenario stayed within its budget and allocated nothing per tick"),
                new(ExitCode.ScenarioFailed, "a scenario was over its budget or allocated while it ran"),
                VerbExit.UsageError(TheCommandLineWasWrong),
                VerbExit.EngineError("a scenario or the build it was judged against could not be run"),
            ],
            (options, host) => host.Machine is { } machine
                ? BenchCommand.Run(options, host.Output, host.Error, host.Time, machine, host.BenchScenarios)
                : BenchSuites.Bench(options, host.Output, host.Error, host.Time, BenchmarkHost.OfThisProcess)),
        new(
            "bisect",
            "Finds where two recordings of the same scenario first part ways: the tick, the stores that "
                + "differ there and the entity or row and field inside them. Each run is re-simulated once, "
                + "no further than the end of the checkpoint interval their trails disagree in, or, for two "
                + "runs of different lengths whose shared checkpoints agree, the last tick both of them ran.",
            "<run> <run>",
            [
                VerbOption.Alone("--json", "Print the report as JSON instead of as text."),
                new("--limit", "count", "How many of the differences at that tick to print."),
                new("--from", "index", "Which difference the page starts at, which its next says."),
                new(
                    "--snapshots",
                    "folder",
                    "Write both worlds as they stood at that tick there, to diff with econ diff."),
                new("--threads", "count", "How many tick workers each playback runs on."),
                new(
                    "--pack",
                    "folder",
                    "A content pack both runs' worlds were built from, once per pack, so the two "
                        + "re-simulations read the content the runs read."),
            ],
            [
                VerbExit.Ok(
                    "the two runs never part ways over the ticks both of them ran: every checkpoint they "
                        + "share holds the same hash, and so does every tick after the last of those"),
                new(
                    ExitCode.DifferencesFound,
                    "the two runs part ways, and the report says where; or a pack named holds a fault and "
                        + "so was not read"),
                VerbExit.UsageError(
                    $"{TheCommandLineWasWrong}, a run whose replay cannot be read, two runs that cannot be "
                        + "lined up tick for tick, or a run that does not play its own recording back"),
                VerbExit.EngineError("a system threw while one of the two runs was being re-simulated"),
            ],
            (options, host) => BisectCommand.Run(options, host)),
        new(
            "call",
            "Asks the world an econ serve is holding to do one thing and prints the JSON it answered. With "
                + "no method named, lists every method a served world answers and what each of them takes.",
            "[<method> [--<argument> <value>]...]",
            [
                VerbOption.Alone("--json", "Print the list of methods as JSON instead of as text."),
                new("--run", "folder", "The run folder of the world to call, instead of the newest one being served."),
                new("--runs", "folder", "Where run folders are looked for, 'runs' by default."),
            ],
            [
                VerbExit.Ok("the world answered the request"),
                VerbExit.UsageError($"{TheCommandLineWasWrong}, or a method no served world answers"),
                VerbExit.EngineError(
                    "no world is being served out of that run folder, or the world answered that the "
                        + "request failed; the answer says which"),
            ],
            (options, host) => CallCommand.Run(options, host.Output, host.Error)),
        new(
            "compare-pictures",
            "Compares a rendered picture with the reference picture stored for a machine, pixel for pixel, "
                + "and says how far apart they are and where to look.",
            "<reference> <actual>",
            [
                VerbOption.Alone("--json", "Print the comparison as JSON instead of as text."),
                new(
                    "--difference",
                    "file",
                    "Where to write a picture of the difference, written only when the pictures differ."),
            ],
            [
                VerbExit.Ok("every pixel of the two pictures is the same"),
                new(ExitCode.DifferencesFound, "the pictures are of different sizes, or at least one pixel differs"),
                VerbExit.UsageError(TheCommandLineWasWrong),
                VerbExit.EngineError(
                    "a picture is not there or could not be read, or the difference picture could not be "
                        + "written"),
            ],
            (options, host) => ComparePicturesCommand.Run(options, host)),
        new(
            "content",
            "Loads a set of content packs through the API a game uses and shows what it found: the load "
                + "order, where one path comes from, the rules the defs carry, one def as it was loaded, "
                + "every def ID, and every fault with its place; or writes the editor schema of every kind "
                + "of content it knows.",
            "validate|file|rules|def|ids|schema|write <pack>... (or: schema <folder>)",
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
                options, host.Output, host.Error, host.Catalog.DefTypes(), host.Catalog.RuleValues(),
                host.Catalog.IdsWithVersions)),
        new(
            "diag",
            "Runs the engine's fixed diagnostics workload and leaves a run folder holding its log, its "
                + "metrics and its trace.",
            Takes: null,
            [
                VerbOption.Alone("--json", "Print the run's ID and files as JSON instead of as text."),
                new("--runs", "folder", "Where the run folder is made, 'runs' by default."),
                new("--threads", "count", "How many threads the systems may split their work across."),
            ],
            [
                VerbExit.Ok("the workload ran and its files were written"),
                VerbExit.UsageError(TheCommandLineWasWrong),
            ],
            (options, host) => DiagCommand.Run(options, host.Output, host.Error, host.Time, host.Mods)),
        new(
            "diff",
            "Lists how the state in one snapshot file differs from the state in another: the store, the row "
                + "or entity, the field and what each of the two holds there, or that a store is only one "
                + "of theirs. The exit code says whether there were any differences at all.",
            "<snapshot> <snapshot>",
            [
                VerbOption.Alone("--json", "Print the differences as JSON instead of as text."),
                new("--limit", "count", "How many differences to print before the total."),
                new("--from", "index", "Which difference the page starts at, which its next says."),
                new("--max-bytes", "count", "The most bytes of state to read out of either snapshot."),
                new("--entities", "count", "The most entity IDs either world the states are read into may hold."),
            ],
            [
                VerbExit.Ok("the two states are the same: nothing differs"),
                new(ExitCode.DifferencesFound, "the two states differ, and the differences were listed"),
                VerbExit.UsageError(TheCommandLineWasWrong),
                VerbExit.EngineError(
                    "a snapshot could not be read, or holds a store this binary has no module for; the "
                        + "message says which file and where reading stopped"),
            ],
            (options, host) => DiffCommand.Run(options, host)),
        new(
            "hash-trail",
            "Writes the hash trail of one named trail: every value it hashes, each beside its hash, as the "
                + "file two builds or two machines are compared by. The trail 'engine' writes the engine's "
                + "own numbers, IDs and one world's every tick; the trail 'content' writes the content "
                + "fingerprint of the engine's generated pack, with and without a mod pack over it.",
            "<trail>",
            [
                new("--out", "file", "Where the trail is written."),
                VerbOption.Alone("--json", "Print a summary of what was written as JSON instead of as text."),
            ],
            [
                VerbExit.Ok("the trail was written"),
                VerbExit.UsageError(TheCommandLineWasWrong),
                VerbExit.EngineError("the trail could not be written"),
            ],
            (options, host) => HashTrailCommand.Run(options, host.Output, host.Error, host.TrailSections)),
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
            "Says which engine this binary is, which contract version it speaks and what it would run on.",
            Takes: null,
            [VerbOption.Alone("--json", "Print the description as JSON instead of as text.")],
            [
                VerbExit.Ok(NothingWasWrong),
                VerbExit.UsageError(TheCommandLineWasWrong),
            ],
            (options, host) => InfoCommand.Run(options, host.Output, host.Error)),
        new(
            "inspect",
            "Says what a snapshot file holds: its summary where no query was given, which costs a hash of "
                + "every store's state, and otherwise the answer to that query, word for word as a running "
                + "world answers it.",
            "<snapshot> [<query>]",
            [
                VerbOption.Alone("--json", "Print the summary or the answer as JSON instead of as text."),
                new("--limit", "count", "How many entries of a list to print before the total."),
                new("--from", "index", "Which entry a list starts at, which an answer's next says."),
                new("--max-bytes", "count", "The most bytes of state to read out of the snapshot."),
                new("--entities", "count", "The most entity IDs the world a query is answered on may hold."),
                new("--image", "file", "Write a picture of the grid store the query names to this file."),
                new("--column", "index", "Which column of that store the picture is of, 0 where not given."),
                new(
                    "--pack",
                    "folder",
                    "A content pack the snapshot's world was built from, once per pack, so a query of a def "
                        + "or of the ID table is answered."),
            ],
            [
                VerbExit.Ok(NothingWasWrong),
                new(
                    ExitCode.NothingInTheSnapshot,
                    "the snapshot holds no store, row, field, entity, series or def of the name the query "
                        + "gives, the store a picture was asked of is no grid of numbers in that column, or "
                        + "a pack named holds a fault and so was not read"),
                VerbExit.UsageError(TheCommandLineWasWrong),
                VerbExit.EngineError("the snapshot could not be read; the message says where reading stopped"),
            ],
            (options, host) => InspectCommand.Run(options, host)),
        new(
            "replay",
            "Plays a recorded run back from its replay file alone and holds it to the state hash of every "
                + "checkpoint the recording took, saying the first tick whose hash differs. Given the failure "
                + "bundle a failed run wrote, plays that run's failure back instead and says whether the same "
                + "failure came back.",
            "<replay or bundle>",
            [
                VerbOption.Alone("--json", "Print what the playback found as JSON instead of as text."),
                new("--threads", "count", "How many threads the systems may split their work across."),
                new(
                    "--pack",
                    "folder",
                    "A content pack the recorded run's world was built from, once per pack, so the playback "
                        + "reads the content the run read."),
            ],
            [
                VerbExit.Ok("every checkpoint the recording holds was compared and every hash was equal"),
                new(
                    ExitCode.ScenarioFailed,
                    "a checkpoint's hash differs, or one of them is at no tick this world hashes; of a "
                        + "bundle, the failure in it came back, or it did not come back the same way; or a "
                        + "pack named holds a fault and so was not read"),
                VerbExit.UsageError(
                    "a usage error: an unknown option, a replay or bundle this build cannot read, or one "
                        + "recorded on another engine version, another module list or content of another "
                        + "size, which means nothing here"),
                VerbExit.EngineError(
                    "a system threw while the replay played back, or the recording reloaded its content "
                        + "at a tick, which a playback stops at, naming that tick and the content on "
                        + "both sides of it; the message says where. Of a bundle, the engine error it "
                        + "holds came back as it was recorded"),
            ],
            (options, host) => ReplayCommand.Run(options, host.Output, host.Error, host.Time, host.Catalog)),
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
        new(
            "run",
            "Runs one scenario file and leaves a run folder holding its report, its log and the trace it was "
                + "asked for, or plays it as the peers of one game and compares their state as it goes.",
            "<scenario>",
            [
                new(
                    "--from",
                    "index",
                    "Which watch change the printed page of them starts at, or which missing pack and name "
                        + "the page of a refused load starts at."),
                VerbOption.Alone(
                    "--hitches",
                    "Record every tick over the scenario's hitch budget with its zones, as a run does by default."),
                VerbOption.Alone("--json", "Print a bounded summary of the run as JSON instead of as text."),
                new(
                    "--load",
                    "save",
                    "Restore this save into the world the scenario's packs build, before its first tick. A "
                        + "save whose state needs content not loaded here loads nothing and says what it needs."),
                VerbOption.Alone("--no-hitches", "Record no tick that goes over the scenario's hitch budget."),
                new(
                    "--peers",
                    "count",
                    "Play the scenario as this many peers of one game in this process, 2 to 8, comparing "
                        + "their state at every checkpoint instead of writing a run folder."),
                new("--runs", "folder", "Where the run folder is made, 'runs' by default."),
                new(
                    "--save",
                    "file",
                    "Write the world the run ends with to this file as a save, with the content it was "
                        + "built over recorded in it."),
                VerbOption.Alone(
                    "--snapshot",
                    "Keep the world the run ends with as world.snapshot, for econ inspect to answer on."),
                new("--threads", "count", "How many threads the systems may split their work across."),
                VerbOption.Alone("--trace", "Write trace.json as well, holding every zone of every tick."),
                new(
                    "--watch",
                    "query",
                    "Log every change a system makes to this state, once per query watched."),
            ],
            [
                VerbExit.Ok("every claim held, the world kept every rule, and every peer of a peered run agreed"),
                new(
                    ExitCode.ScenarioFailed,
                    "a claim did not hold, the world broke a rule, or peers did not share a store's state at a checkpoint"),
                VerbExit.UsageError(TheCommandLineWasWrong),
                VerbExit.EngineError(
                    "a system or an invariant threw, a peered run's start was refused because its peers "
                        + "would not simulate the same game, or a save given to --load was refused because "
                        + "its state refers to content not loaded here, which lists every missing pack and "
                        + "name with how many references the state holds to each; the answer says where"),
            ],
            (options, host) => RunCommand.Run(options, host.Output, host.Error, host.Time, host.Catalog)),
        new(
            "serve",
            "Hosts one scenario file's world for control clients instead of running its ticks: it waits at "
                + "tick 0 until one of them steps it, and leaves the run folder a run leaves when one of "
                + "them stops it.",
            "<scenario>",
            [
                VerbOption.Alone(
                    "--hitches",
                    "Record every tick over the scenario's hitch budget with its zones, as a serve does by default."),
                VerbOption.Alone(
                    "--json",
                    "Print a bounded summary of the run as JSON when the serve ends, instead of as text."),
                VerbOption.Alone("--no-hitches", "Record no tick that goes over the scenario's hitch budget."),
                new("--runs", "folder", "Where the run folder is made, 'runs' by default."),
                new("--threads", "count", "How many threads the systems may split their work across."),
                VerbOption.Alone("--trace", "Write trace.json as well, holding every zone of every tick."),
            ],
            [
                VerbExit.Ok("a client stopped the serve and every claim the scenario made held"),
                new(ExitCode.ScenarioFailed, "a claim the scenario made did not hold"),
                VerbExit.UsageError(TheCommandLineWasWrong),
                VerbExit.EngineError(
                    "a system threw while the world ticked, or the serve stopped listening before a client "
                        + "stopped it; the report says where"),
            ],
            (options, host) => ServeCommand.Run(options, host.Output, host.Error, host.Time, host.Catalog)),
        new(
            "sweep",
            "Runs one scenario file once per seed of a range, every world in this process on one worker "
                + "pool, and leaves a run folder holding each world's report and one over all of them.",
            "<scenario> --seeds a..b",
            [
                VerbOption.Alone(
                    "--hitches",
                    "Record every tick over the scenario's hitch budget with its zones, as a sweep does by default."),
                VerbOption.Alone("--json", "Print a bounded summary of the sweep as JSON instead of as text."),
                VerbOption.Alone("--no-hitches", "Record no tick that goes over the scenario's hitch budget."),
                new("--runs", "folder", "Where the run folder is made, 'runs' by default."),
                new("--seeds", "a..b", "The seeds to run a world for, both of them run. Required."),
                new("--skip", "n", "How many worlds to pass over before the page that is printed."),
                new("--threads", "count", "How many threads the systems may split their work across."),
                VerbOption.Alone("--trace", "Write each world's trace.json as well, holding every zone of every tick."),
            ],
            [
                VerbExit.Ok("every world held: every claim of every seed was true and every rule was kept"),
                new(
                    ExitCode.ScenarioFailed,
                    "a claim did not hold or a rule broke in at least one world; the report says which seeds"),
                VerbExit.UsageError(TheCommandLineWasWrong),
                VerbExit.EngineError(
                    "a system or an invariant threw while one of the worlds ticked; that world's report says where"),
            ],
            (options, host) => SweepCommand.Run(options, host.Output, host.Error, host.Time, host.Catalog)),
    ];
}
