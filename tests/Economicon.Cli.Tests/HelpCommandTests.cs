// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Persistence;
using Economicon.Platform;
using Economicon.Session;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The verb <c>econ help</c>, and the one table the binary dispatches by. The table is the only list of
/// verbs there is: <c>help</c> prints it and <see cref="Program"/> looks a verb up in it, so a verb the
/// binary runs and a verb help names cannot come apart. This is how an agent learns what the binary can do
/// without reading its code (.claude/rules/visibility.md).
/// </summary>
public class HelpCommandTests
{
    private const int Ok = 0;
    private const int UsageError = 2;
    private const int EngineError = 3;

    // Every option econ run takes, in the order its usage line writes them.
    private static readonly string[] TheRunVerbsOptions = [
        "--crash", "--from", "--hitches", "--json", "--load", "--no-hitches", "--peers", "--reports", "--runs",
        "--save", "--snapshot", "--threads", "--trace", "--watch",
    ];

    private static readonly string[] TheServeVerbsOptions =
        ["--crash", "--hitches", "--json", "--no-hitches", "--reports", "--runs", "--threads", "--trace"];

    private static readonly string[] TheCallVerbsOptions = ["--json", "--run", "--runs"];

    // What the binary answers a word that is no verb of its own with.
    private const string UnknownCommand = "Unknown command";

    /// <summary>
    /// Every entry of the table is a verb the binary dispatches: handed its name and an option no verb has,
    /// the binary answers with that verb's own usage and never with the unknown-command line. An entry
    /// nothing dispatches would fail here.
    /// </summary>
    [Test]
    [TestCaseSource(nameof(EveryVerb))]
    public void Run_OfAVerbTheTableNames_ReachesThatVerb_AndNotTheUnknownCommandLine(string verb)
    {
        var exitCode = TheBinary([verb, "--no-verb-has-this-option"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error + output, Does.Not.Contain(UnknownCommand));
            Assert.That(exitCode, Is.EqualTo(UsageError));
        });
    }

    /// <summary>
    /// A word the table has not is no verb: exit 2, and the message names the verbs the table does have, so
    /// a reader is told what to type instead of what not to.
    /// </summary>
    [Test]
    public void Run_OfAWordTheTableHasNot_ExitsTwo_NamingEveryVerbTheTableHas()
    {
        var exitCode = TheBinary(["sweeep"], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain(UnknownCommand).And.Contain("sweeep"));
            Assert.That(error, Does.Contain(string.Join(", ", EveryVerb())));
        });
    }

    // What --json lists is the table itself: the same names, in the same order.
    [Test]
    public void Help_WithJson_ListsEveryVerbOfTheTableInItsOrder()
    {
        var exitCode = TheBinary(["help", "--json"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(VerbNamesOf(output), Is.EqualTo(EveryVerb()));
        });
    }

    // Ordinal order, not the running culture's: the list help prints and the one an unknown verb is answered
    // with read the same on every machine, and a verb put in the table out of place is caught here rather
    // than by a copy of the names written down in a test (progress.md, T10).
    [Test]
    public void Help_WithJson_ListsTheVerbsInOrdinalOrderOfTheirNames()
    {
        TheBinary(["help", "--json"], out var output, out _);

        Assert.That(VerbNamesOf(output), Is.Ordered.Using<string>(StringComparer.Ordinal));
    }

    // Every verb is listed with what it does, the options it takes and the codes it can leave behind: an
    // agent reads this instead of the source to learn how to call one.
    [Test]
    [TestCaseSource(nameof(EveryVerb))]
    public void Help_WithJson_GivesEveryVerbItsSummaryOptionsAndExitCodes(string verb)
    {
        TheBinary(["help", "--json"], out var output, out _);

        var listed = TheVerbNamed(output, verb);
        Assert.Multiple(() =>
        {
            Assert.That(listed.GetProperty("summary").GetString(), Is.Not.Empty);
            Assert.That(ExitCodesOf(listed), Is.Not.Empty.And.All.InRange(ExitCode.Ok, ExitCode.NothingOfThatName));
            Assert.That(
                listed.GetProperty("options").EnumerateArray().Select(option => option.GetProperty("name").GetString()),
                Is.Unique);
        });
    }

    // The options of the verb this goal adds, as the verb's own usage line takes them.
    [Test]
    public void Help_WithJson_GivesTheRunVerbEveryOptionItTakes()
    {
        TheBinary(["help", "--json"], out var output, out _);

        Assert.That(OptionNamesOf(output, "run"), Is.EqualTo(TheRunVerbsOptions));
    }

    // The two verbs the control API adds, out of the one table the binary dispatches by: an agent that
    // reads this knows how to host a world and how to call it without opening the source.
    [Test]
    public void Help_WithJson_GivesTheServeAndCallVerbsEveryOptionTheyTake()
    {
        TheBinary(["help", "--json"], out var output, out _);

        Assert.Multiple(() =>
        {
            Assert.That(OptionNamesOf(output, "serve"), Is.EqualTo(TheServeVerbsOptions));
            Assert.That(OptionNamesOf(output, "call"), Is.EqualTo(TheCallVerbsOptions));
            Assert.That(ExitCodesOf(TheVerbNamed(output, "call")), Is.EqualTo(new[] { Ok, UsageError, EngineError }));
        });
    }

    /// <summary>
    /// The options a picture of a store's column is asked for with, each with the argument it takes and the
    /// exit code a store or a column no picture can be drawn from leaves: what an agent reads before it
    /// draws one (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void Help_WithJson_GivesTheInspectVerbThePictureOptionsAndWhatARefusalExitsWith()
    {
        TheBinary(["help", "--json"], out var output, out _);

        var inspect = TheVerbNamed(output, "inspect");
        Assert.Multiple(() =>
        {
            Assert.That(
                inspect.GetProperty("options").EnumerateArray()
                    .Where(option => option.GetProperty("name").GetString() is "--image" or "--column")
                    .Select(option => (
                        option.GetProperty("name").GetString(), option.GetProperty("argument").GetString())),
                Is.EqualTo(new[] { ("--image", "file"), ("--column", "index") }));
            Assert.That(ExitCodesOf(inspect), Does.Contain(ExitCode.NothingInTheSnapshot));
            Assert.That(MeaningOf(inspect, ExitCode.NothingInTheSnapshot), Does.Contain("picture"));
        });
    }

    /// <summary>The options econ diff takes, in the order help lists them.</summary>
    private static readonly string[] TheDiffOptions =
        ["--json", "--limit", "--from", "--max-bytes", "--entities"];

    /// <summary>
    /// How a tool learns to compare two snapshots: the options that bound the listing, and the exit code
    /// that says the two states differ, which is what a script reads the answer off
    /// (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void Help_WithJson_GivesTheDiffVerbItsPagingOptionsAndTheCodeDifferencesLeave()
    {
        TheBinary(["help", "--json"], out var output, out _);

        var diff = TheVerbNamed(output, "diff");
        Assert.Multiple(() =>
        {
            Assert.That(
                diff.GetProperty("usage").GetString(),
                Does.StartWith("econ diff <snapshot> <snapshot>"));
            Assert.That(
                diff.GetProperty("options").EnumerateArray()
                    .Select(option => option.GetProperty("name").GetString()),
                Is.EqualTo(TheDiffOptions));
            Assert.That(
                ExitCodesOf(diff),
                Is.EqualTo(new[] { Ok, ExitCode.DifferencesFound, UsageError, EngineError }));
            Assert.That(MeaningOf(diff, ExitCode.DifferencesFound), Does.Contain("differ"));
        });
    }

    /// <summary>The options econ bisect takes, in the order help lists them.</summary>
    private static readonly string[] TheBisectOptions =
        ["--json", "--limit", "--from", "--snapshots", "--threads", "--pack"];

    /// <summary>
    /// How a tool learns to find where two runs part ways: the option that leaves it the two worlds at that
    /// tick to diff, and every code the verb can leave, each with what it means - the codes a script reads
    /// the answer off are the ones this list documents (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void Help_WithJson_GivesTheBisectVerbItsSnapshotOptionAndEveryCodeItCanLeave()
    {
        TheBinary(["help", "--json"], out var output, out _);

        var bisect = TheVerbNamed(output, "bisect");
        Assert.Multiple(() =>
        {
            Assert.That(bisect.GetProperty("usage").GetString(), Does.StartWith("econ bisect <run> <run>"));
            Assert.That(
                bisect.GetProperty("options").EnumerateArray()
                    .Select(option => option.GetProperty("name").GetString()),
                Is.EqualTo(TheBisectOptions));
            Assert.That(
                bisect.GetProperty("options").EnumerateArray()
                    .First(option => option.GetProperty("name").GetString() is "--snapshots")
                    .GetProperty("argument").GetString(),
                Is.EqualTo("folder"));
            Assert.That(
                ExitCodesOf(bisect),
                Is.EqualTo(new[] { Ok, ExitCode.DifferencesFound, UsageError, EngineError }));
            Assert.That(MeaningOf(bisect, ExitCode.DifferencesFound), Does.Contain("part ways"));
            Assert.That(MeaningOf(bisect, EngineError), Does.Contain("re-simulated"));
        });
    }

    /// <summary>
    /// The file formats this goal defines, each with the version its files carry, so a tool that reads a run
    /// knows which format it is about to read before it opens one.
    /// </summary>
    [Test]
    public void Help_WithJson_ListsTheFileFormatsWithTheirVersionsAndWhereTheyAreDocumented()
    {
        TheBinary(["help", "--json"], out var output, out _);

        var formats = TheAnswer(output).GetProperty("formats").EnumerateArray()
            .Select(format => (
                format.GetProperty("name").GetString(),
                format.GetProperty("formatVersion").GetInt32(),
                format.GetProperty("documented").GetString()))
            .ToArray();
        Assert.That(formats, Is.EqualTo(new[]
        {
            ("commands.ecmd", CommandLogWriter.Format, "docs/formats/command-log-file.md"),
            ("control.json", ConnectionFile.Format, "docs/formats/connection-file.md"),
            ("crash.json", Reports.ReportOnDisk.FormatVersionOf(Reports.ReportKind.Crash), "docs/formats/crash-report-file.md"),
            ("failure.ebun", FailureBundleWriter.Format, "docs/formats/failure-bundle-file.md"),
            ("moment.json", Reports.ReportOnDisk.FormatVersionOf(Reports.ReportKind.Moment),
                "docs/formats/moment-report-file.md"),
            ("replay.erpl", ReplayWriter.Format, "docs/formats/replay-file.md"),
            ("report.json", RunReport.Format, "docs/formats/report-file.md"),
            ("save.esav", SaveWriter.Format, "docs/formats/save-file.md"),
            ("scenario file", ScenarioFile.Format, "docs/formats/scenario-file.md"),
            ("settings.json", SettingsFile.Format, "docs/formats/settings-file.md"),
            ("sweep report.json", SweepReport.Format, "docs/formats/sweep-report-file.md"),
        }));
    }

    /// <summary>
    /// Every form a state query takes, so an agent writing a claim or a query learns them from the binary
    /// itself rather than from the code (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void Help_WithJson_ListsEveryFormAStateQueryTakesAndWhereTheyAreDocumented()
    {
        TheBinary(["help", "--json"], out var output, out _);

        var query = TheAnswer(output).GetProperty("stateQuery");
        Assert.Multiple(() =>
        {
            Assert.That(
                query.GetProperty("forms").EnumerateArray().Select(form => form.GetString()),
                Is.EqualTo(StateQuery.Forms));
            Assert.That(
                query.GetProperty("documented").GetString(), Is.EqualTo("docs/formats/state-query.md"));
        });
    }

    // A person reading plain help sees the same forms, beside the file formats they are written in.
    [Test]
    public void Help_WithoutJson_PrintsEveryFormAStateQueryTakes()
    {
        TheBinary(["help"], out var output, out _);

        Assert.That(output, Does.Contain(StateQuery.Form).And.Contain(StateQuery.SeriesForm));
    }

    // Without --json the same facts are printed for a person to read: every verb with its options and the
    // codes it can leave behind.
    [Test]
    public void Help_WithoutJson_PrintsEveryVerbWithItsOptionsAndItsExitCodes()
    {
        var exitCode = TheBinary(["help"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output, Does.Contain("econ run").And.Contain("--threads").And.Contain("3"));
            Assert.That(EveryVerb().All(verb => output.Contains($"econ {verb}", StringComparison.Ordinal)));
        });
    }

    // Its own option is the only one it has: anything else is a mistake, answered with the usage line.
    [Test]
    public void Help_WithAnOptionItDoesNotKnow_ExitsTwo_NamingItsUsage()
    {
        var exitCode = TheBinary(["help", "--verbose"], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("Usage: econ help").And.Contain("--verbose"));
        });
    }

    // The engine the help is of, as econ info --json names it: a reader keeps a help answer beside a build.
    [Test]
    public void Help_WithJson_NamesTheEngineAndItsContractVersion()
    {
        TheBinary(["help", "--json"], out var output, out _);

        Assert.That(
            (TheAnswer(output).GetProperty("engine").GetString(),
                TheAnswer(output).GetProperty("contractVersion").GetInt32()),
            Is.EqualTo((EngineInfo.Name, EngineInfo.ContractVersion)));
    }

    // One byte ends the line, whatever newline the writer or the platform would choose, as econ info --json
    // ends its own: a machine compares this answer between builds and platforms.
    [Test]
    public void Help_WithJson_EndsItsLineWithTheOneByte()
    {
        TheBinary(["help", "--json"], out var output, out _);

        Assert.That(output, Does.EndWith("}\n").And.Not.Contain("\r"));
    }

    /// <summary>
    /// What exit 2 of <c>econ replay</c> means names every replay a playback refuses, not only a command
    /// line it cannot take: one recorded on another engine version or another module list. A tool reads
    /// why a playback refused out of help, without reading the engine's code.
    /// </summary>
    [Test]
    public void Help_WithJson_SaysReplayExitsTwoOnAReplayRecordedElsewhere()
    {
        TheBinary(["help", "--json"], out var output, out _);

        var means = TheVerbNamed(output, "replay").GetProperty("exitCodes").EnumerateArray()
            .Single(code => code.GetProperty("code").GetInt32() == UsageError)
            .GetProperty("means").GetString();

        Assert.That(means, Does.Contain("engine version").And.Contain("module list"));
    }

    /// <summary>
    /// A replay records how many defs its run read and never the defs themselves, so a playback of a run
    /// over content is given the packs on the command line. Both verbs that play a recording back take them
    /// the way <c>econ inspect</c> does, and help says so for each, with what the option takes.
    /// </summary>
    [TestCase("replay")]
    [TestCase("bisect")]
    public void Help_WithJson_GivesEveryPlaybackVerbThePackOption(string verb)
    {
        TheBinary(["help", "--json"], out var output, out _);

        var pack = TheVerbNamed(output, verb).GetProperty("options").EnumerateArray()
            .Single(option => option.GetProperty("name").GetString() is "--pack");

        Assert.Multiple(() =>
        {
            Assert.That(pack.GetProperty("argument").GetString(), Is.EqualTo("folder"));
            Assert.That(pack.GetProperty("means").GetString(), Does.Contain("content pack"));
        });
    }

    /// <summary>
    /// <c>econ replay</c> takes a failure bundle as well as a replay, so help says so where a reader looks
    /// for what the verb takes, and says what each end of a bundled failure leaves the shell: the failure
    /// coming back as it did, and the engine error that was bundled.
    /// </summary>
    [Test]
    public void Help_WithJson_SaysReplayAlsoPlaysAFailureBundleBack()
    {
        TheBinary(["help", "--json"], out var output, out _);

        var replay = TheVerbNamed(output, "replay");
        var failed = MeansOf(replay, ExitCode.ScenarioFailed);
        Assert.Multiple(() =>
        {
            Assert.That(replay.GetProperty("takes").GetString(), Does.Contain("bundle"));
            Assert.That(replay.GetProperty("summary").GetString(), Does.Contain("bundle"));
            Assert.That(failed, Does.Contain("bundle"));
            Assert.That(MeansOf(replay, ExitCode.EngineError), Does.Contain("bundle"));
        });
    }

    private static string MeansOf(JsonElement verb, int code) => verb.GetProperty("exitCodes")
        .EnumerateArray()
        .Single(entry => entry.GetProperty("code").GetInt32() == code)
        .GetProperty("means").GetString()!;

    private static JsonElement TheVerbNamed(string json, string verb) => VerbsOf(json)
        .Single(entry => string.Equals(entry.GetProperty("name").GetString(), verb, StringComparison.Ordinal));

    /// <summary>
    /// What an agent needs out of help to read a report it has never seen: that both kinds of report are
    /// there, where they sit when nothing names a folder, how to name another, that the listing pages, and
    /// where each manifest is written down (goal.md, "Agents find, list and read reports").
    /// </summary>
    [Test]
    public void Help_WithJson_SaysWhereReportsAreHowToPageThemAndWhereBothManifestsAreWrittenDown()
    {
        TheBinary(["help", "--json"], out var output, out _);

        var report = TheVerbNamed(output, "report");
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("summary").GetString(),
                Does.Contain("docs/formats/crash-report-file.md")
                    .And.Contain("docs/formats/moment-report-file.md"),
                "both manifests are written down where the verb's own help names them");
            Assert.That(MeansOf(report, "--reports"),
                Does.Contain(Reports.ReportsFolder.Default(EngineInfo.Name)),
                "the folder a reader finds reports in when it names none");
            Assert.That(MeansOf(report, "--limit"), Is.Not.Empty);
            Assert.That(MeansOf(report, "--skip"), Does.Contain("page"),
                "how a listing of more reports than one page holds is read");
        });
    }

    private static string MeansOf(JsonElement verb, string option) =>
        verb.GetProperty("options").EnumerateArray()
            .Single(listed => string.Equals(
                listed.GetProperty("name").GetString(), option, StringComparison.Ordinal))
            .GetProperty("means").GetString()!;

    private static string[] EveryVerb() => [.. Verbs.All.Select(verb => verb.Name)];

    private static string[] VerbNamesOf(string json) =>
        [.. VerbsOf(json).Select(verb => verb.GetProperty("name").GetString()!)];

    private static string[] OptionNamesOf(string json, string verb) =>
    [
        .. TheVerbNamed(json, verb)
            .GetProperty("options").EnumerateArray().Select(option => option.GetProperty("name").GetString()!),
    ];

    // What the verb says it leaves this code behind for.
    private static string MeaningOf(JsonElement verb, int code) =>
        verb.GetProperty("exitCodes").EnumerateArray()
            .Single(listed => listed.GetProperty("code").GetInt32() == code)
            .GetProperty("means").GetString()!;

    private static int[] ExitCodesOf(JsonElement verb) =>
        [.. verb.GetProperty("exitCodes").EnumerateArray().Select(code => code.GetProperty("code").GetInt32())];

    private static JsonElement[] VerbsOf(string json) => [.. TheAnswer(json).GetProperty("verbs").EnumerateArray()];

    private static JsonElement TheAnswer(string json) => JsonDocument.Parse(json).RootElement;

    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(args, written, problems);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
