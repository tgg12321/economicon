// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Reports;

namespace Economicon.Cli;

/// <summary>
/// The verbs that read what a run left behind and say what is in it or how two of them differ: snapshots,
/// recordings, hash trails, rendered pictures and the reports a crash left. One of the three groups
/// <see cref="Verbs.All"/> is assembled from.
/// </summary>
internal static partial class Verbs
{
    /// <summary>
    /// Where <c>econ report</c> reads reports when the command line names no folder, which is what a reader
    /// with no folder in hand needs to be told to find any at all (.claude/rules/visibility.md).
    /// </summary>
    private static readonly string TheDefaultReportsFolder = ReportsFolder.Default(EngineInfo.Name);

    /// <summary>
    /// Where the two report manifests are written down, named in the one place a reader of the verb's help
    /// is looking; <c>econ help</c> prints both beside every other format with its version.
    /// </summary>
    private const string ReportsAreDocumented =
        "docs/formats/crash-report-file.md and docs/formats/moment-report-file.md";

    private static IReadOnlyList<CommandVerb> TheVerbsThatReadWhatARunLeft { get; } =
    [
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
            "report",
            "Lists and reads the reports on this machine, the ones a crash left behind and the ones a "
                + "player asked for at a moment of play alike: a listing, newest first whichever kind each "
                + "is, of what each one is "
                + "about - what a run came to with the mod any error was raised in, or the note the player "
                + "typed with the ticks his picture and his save stand at - and one report whole: its "
                + "manifest, the whole chain of errors or the note as it was submitted, the records of the "
                + "run's own log, and the paths of the picture, the save and the rest of the evidence rather "
                + "than their bytes. Reads no running game and needs none: every answer comes from the "
                + "files in a report folder, which may be read wherever it has been copied to. The two "
                + "manifests are "
                + ReportsAreDocumented
                + ".",
            "list|read [<id or folder>]",
            [
                VerbOption.Alone("--json", "Print the listing or the report as JSON instead of as text."),
                new(
                    "--reports",
                    "folder",
                    "Where the reports are, over the folder this system keeps the engine's own in ("
                        + TheDefaultReportsFolder
                        + "); a game keeps its reports under its own name."),
                new(
                    "--limit",
                    "count",
                    "How many reports to print before the total, the ones written most recently first "
                        + "whether a crash left them or a player asked for them."),
                new("--skip", "count", "How many of them, newest first, to pass over, which is how a "
                        + "listing of more reports than one page holds is read a page at a time."),
                new("--log-records", "count", "How many of the report's log records to print, the last first."),
            ],
            [
                VerbExit.Ok("the reports were listed, or the report was read - finished or not"),
                VerbExit.UsageError(
                    "a usage error: an unknown option, or a report whose manifest is of a shape this build "
                        + "cannot read, which means nothing here"),
                VerbExit.EngineError("the report's manifest could not be opened at all"),
                new(ExitCode.NothingOfThatName, "'read' was given an id no report has and no folder of one"),
            ],
            (options, host) => ReportCommand.Run(options, host.Output, host.Error)),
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
    ];
}
