// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ report</c>: how an agent reads the reports a game's crashes left, without a window and without
/// the game (goal.md, "Agents can read them"). The listing is bounded, has a total and pages, and a report
/// nothing can be made of is listed beside the rest rather than taking the listing down.
/// </summary>
public class ReportCommandTests
{
    // Design section 9: 0 ok, 2 usage error, 4 nothing of that name.
    private const int Ok = 0;

    private const int UsageError = 2;

    private const int NothingOfThatName = 4;

    private const string Manifest = "crash.json";

    private const string Log = "log.jsonl";

    private const string Commands = "commands.ecmd";

    private const string TheFirstReport = "crash-20261201-000000-0a1b2c";

    private const string TheSecondReport = "crash-20261201-000001-0a1b2c";

    private const string TheError = "The till would not open.";

    private const string TheInnerError = "The drawer is stuck.";

    private const string TheMod = "testthrows";

    private const string MomentManifestFile = "moment.json";

    private const string Picture = "picture.png";

    private const string Save = "save.esav";

    private const string TheMomentReport = "moment-20261201-000002-0a1b2c";

    /// <summary>A moment report written the day before either crash report here, to order a listing by.</summary>
    private const string TheOlderMomentReport = "moment-20261130-235959-0a1b2c";

    /// <summary>What the player typed, in two lines, so that a listing's preview is the first of them.</summary>
    private const string TheNote = "the till jammed when I clicked twice\nand the price went to 0";

    /// <summary>The publication the picture drew, which the save stands two ticks past.</summary>
    private const int ThePictureTick = 7;

    private const int TheSaveTick = 9;

    /// <summary>
    /// The ASCII a note is made of here: one unit short of the bound a preview is cut to, so that the
    /// character after it - one outside the basic plane, which is two UTF-16 units - straddles that bound.
    /// </summary>
    private static readonly string TheAsciiPartOfThatNote =
        new('a', WhatTheManifestSays.MostOfANoteOrErrorListed - 1);

    /// <summary>A note the bound a preview is cut to falls in the middle of a character of.</summary>
    private static readonly string ALongNoteEndingInAnAstralCharacter = TheAsciiPartOfThatNote + "\U0001D11E";

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-report-verb-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    // A game that has never crashed: a folder with nothing in it, or none at all, is no error at all.
    [Test]
    public void ReportList_WithNothingInTheReportsFolder_PrintsNoReportsAndTheTotal()
    {
        var run = Run("report", "list", "--reports", _reports, "--json");

        using var listed = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(listed.RootElement.GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(listed.RootElement.GetProperty("shown").GetArrayLength(), Is.Zero);
            Assert.That(listed.RootElement.GetProperty("reportsFolder").GetString(), Is.EqualTo(_reports));
        });
    }

    [Test]
    public void ReportList_WithTheReportsOfTwoRuns_PrintsTheNewestFirstWithWhatEachRunCameTo()
    {
        AFinishedReport(TheFirstReport);
        AReportOfARunThatDidNotEnd(TheSecondReport);

        var run = Run("report", "list", "--reports", _reports, "--json");

        using var listed = JsonDocument.Parse(run.Output);
        var reports = listed.RootElement.GetProperty("shown");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(listed.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(reports[0].GetProperty("id").GetString(), Is.EqualTo(TheSecondReport));
            Assert.That(reports[0].GetProperty("uncleanExit").GetBoolean(), Is.True);
            Assert.That(reports[0].GetProperty("error").ValueKind, Is.EqualTo(JsonValueKind.Null),
                "a run that did not end left nobody to say what the error was");
            Assert.That(reports[1].GetProperty("id").GetString(), Is.EqualTo(TheFirstReport));
            Assert.That(reports[1].GetProperty("uncleanExit").GetBoolean(), Is.False);
            Assert.That(reports[1].GetProperty("error").GetString(), Does.Contain(TheError));
            Assert.That(reports[1].GetProperty("written").GetDateTimeOffset(),
                Is.EqualTo(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)));
            Assert.That(reports[1].GetProperty("mod").GetProperty("id").GetString(), Is.EqualTo(TheMod),
                "and the mod the error was raised in is named beside it");
        });
    }

    [Test]
    public void ReportList_AskedForOneReportPastTheFirst_PrintsThatPageAndTheTotal()
    {
        AFinishedReport(TheFirstReport);
        AFinishedReport(TheSecondReport);

        var run = Run("report", "list", "--reports", _reports, "--limit", "1", "--skip", "1", "--json");

        using var listed = JsonDocument.Parse(run.Output);
        var reports = listed.RootElement.GetProperty("shown");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(listed.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(listed.RootElement.GetProperty("skipped").GetInt32(), Is.EqualTo(1));
            Assert.That(listed.RootElement.GetProperty("limit").GetInt32(), Is.EqualTo(1));
            Assert.That(reports.GetArrayLength(), Is.EqualTo(1));
            Assert.That(reports[0].GetProperty("id").GetString(), Is.EqualTo(TheFirstReport),
                "the newest was passed over, so the older one is this page");
        });
    }

    /// <summary>
    /// A report of a shape this build cannot read, and one a run died before it could finish: both are
    /// listed with what is known of them, because a reader of a folder of reports is looking for the one
    /// that matters and must not lose the lot over the worst of them (goal.md, "a damaged one included").
    /// </summary>
    [Test]
    public void ReportList_WithADamagedReportAndAnUnfinishedOne_ListsThemBothAndSaysWhatIsWrong()
    {
        AFinishedReport(TheFirstReport);
        File.WriteAllText(Path.Combine(AFolderFor(TheSecondReport), Manifest), "this is not a manifest");

        var run = Run("report", "list", "--reports", _reports, "--json");

        using var listed = JsonDocument.Parse(run.Output);
        var reports = listed.RootElement.GetProperty("shown");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(listed.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(reports[0].GetProperty("problem").GetString(), Is.Not.Null.And.Not.Empty);
            Assert.That(reports[1].GetProperty("problem").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(reports[1].GetProperty("error").GetString(), Does.Contain(TheError));
        });
    }

    [Test]
    public void ReportRead_ByTheIdOfAFinishedReport_GivesTheManifestTheWholeErrorChainTheLogAndTheOtherFiles()
    {
        AFinishedReport(TheFirstReport);

        var run = Run("report", "read", TheFirstReport, "--reports", _reports, "--json");

        using var read = JsonDocument.Parse(run.Output);
        var report = read.RootElement;
        var manifest = report.GetProperty("manifest");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(report.GetProperty("id").GetString(), Is.EqualTo(TheFirstReport));
            Assert.That(report.GetProperty("finished").GetBoolean(), Is.True);
            Assert.That(manifest.GetProperty("thread").GetString(), Is.EqualTo("frame"));
            Assert.That(manifest.GetProperty("tick").GetInt64(), Is.EqualTo(7));
            Assert.That(manifest.GetProperty("error").GetProperty("message").GetString(), Is.EqualTo(TheError));
            Assert.That(
                manifest.GetProperty("error").GetProperty("inner")[0].GetProperty("message").GetString(),
                Is.EqualTo(TheInnerError),
                "the whole chain of errors inside the error, as the report holds it");
            Assert.That(
                report.GetProperty("recentLog").GetProperty("shown")[0].GetProperty("tick").GetInt64(),
                Is.EqualTo(1),
                "the log's own records, read as records and not as bytes");
            Assert.That(ArtifactsIn(report), Is.EqualTo(new[] { Commands, Log }));
            Assert.That(
                PathsIn(report),
                Has.All.StartsWith(Path.Combine(_reports, TheFirstReport)),
                "the other evidence is named by its path and never printed");
        });
    }

    /// <summary>
    /// A report is written to be carried off, so a reader given the folder itself reads it wherever it is,
    /// under whatever name it has there and with no reports folder in sight.
    /// </summary>
    [Test]
    public void ReportRead_ByTheFolderOfAReportCarriedOffSomewhereElse_ReadsItThere()
    {
        var moved = Path.Combine(_reports, "the crash I sent on");
        Directory.Move(AFinishedReport(TheFirstReport), moved);

        var run = Run("report", "read", moved, "--json");

        using var read = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(read.RootElement.GetProperty("id").GetString(), Is.EqualTo("the crash I sent on"));
            Assert.That(read.RootElement.GetProperty("written").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(
                read.RootElement.GetProperty("manifest").GetProperty("error").GetProperty("message").GetString(),
                Is.EqualTo(TheError));
        });
    }

    // The log of a real crash runs to thousands of lines. A reader asks for as many as it wants and is told
    // how many came before them: the records nearest the crash are the ones worth the page.
    [Test]
    public void ReportRead_AskedForFewerLogRecordsThanTheReportHolds_GivesTheLastOfThemAndCountsTheRest()
    {
        AFinishedReport(TheFirstReport);

        var run = Run("report", "read", TheFirstReport, "--reports", _reports, "--log-records", "1", "--json");

        using var read = JsonDocument.Parse(run.Output);
        var log = read.RootElement.GetProperty("recentLog");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(log.GetProperty("records").GetInt32(), Is.EqualTo(3));
            Assert.That(log.GetProperty("notShown").GetInt32(), Is.EqualTo(2));
            Assert.That(log.GetProperty("shown").GetArrayLength(), Is.EqualTo(1));
            Assert.That(log.GetProperty("shown")[0].GetProperty("tick").GetInt64(), Is.EqualTo(3));
        });
    }

    [Test]
    public void ReportRead_OfAnIdNoReportInTheFolderHas_SaysSoAndNamesNothingOfThatName()
    {
        AFinishedReport(TheFirstReport);

        var run = Run("report", "read", TheSecondReport, "--reports", _reports, "--json");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(NothingOfThatName));
            Assert.That(run.Error, Does.Contain(TheSecondReport));
            Assert.That(run.Output, Is.Empty);
        });
    }

    /// <summary>
    /// A manifest this build cannot read: bytes that are no JSON at all, or a shape a later build wrote. The
    /// file the command line named is the answer in both cases, which is a usage error as a replay of a file
    /// this build cannot read is (ExitCode).
    /// </summary>
    /// <summary>
    /// A report may have been sent here by anyone, so its manifest is external data: a log file named
    /// outside the report's own folder is not read, and the reader is told why rather than being handed
    /// whatever that path reaches.
    /// </summary>
    [Test]
    public void ReportRead_OfAManifestNamingALogOutsideTheReport_ReadsNoRecordsAndSaysSo()
    {
        var folder = AFinishedReport(TheFirstReport);
        var elsewhere = Path.Combine("..", TheSecondReport, Log);
        File.WriteAllText(
            Path.Combine(folder, Manifest),
            File.ReadAllText(Path.Combine(folder, Manifest))
                .Replace($"\"file\": \"{Log}\"", $"\"file\": \"{elsewhere.Replace("\\", "/")}\"",
                    StringComparison.Ordinal));

        var run = Run("report", "read", TheFirstReport, "--reports", _reports, "--json");

        using var read = JsonDocument.Parse(run.Output);
        var log = read.RootElement.GetProperty("recentLog");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(log.GetProperty("shown").GetArrayLength(), Is.Zero);
            Assert.That(log.GetProperty("problem").GetString(), Is.Not.Null.And.Not.Empty);
        });
    }

    [TestCase("this is not a manifest")]
    [TestCase("""{"formatVersion": 1000, "uncleanExit": false}""")]
    public void ReportRead_OfAManifestThisBuildCannotRead_SaysSoAsAUsageError(string written)
    {
        File.WriteAllText(Path.Combine(AFolderFor(TheFirstReport), Manifest), written);

        var run = Run("report", "read", TheFirstReport, "--reports", _reports, "--json");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(UsageError));
            Assert.That(run.Error, Does.Contain(Manifest));
            Assert.That(run.Output, Is.Empty);
        });
    }

    /// <summary>
    /// A report whose run died before the manifest was written. The manifest is written last and whole, so
    /// its absence is what says the report was never finished - and whatever evidence did reach the folder
    /// is still worth naming.
    /// </summary>
    [Test]
    public void ReportRead_OfAReportTheRunNeverFinished_SaysSoAndStillNamesWhatReachedTheFolder()
    {
        var folder = AFolderFor(TheFirstReport);
        File.WriteAllText(Path.Combine(folder, Log), TheRunsLog);

        var run = Run("report", "read", TheFirstReport, "--reports", _reports, "--json");

        using var read = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(read.RootElement.GetProperty("finished").GetBoolean(), Is.False);
            Assert.That(read.RootElement.GetProperty("manifest").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(read.RootElement.GetProperty("problem").GetString(), Is.Not.Null.And.Not.Empty);
            Assert.That(ArtifactsIn(read.RootElement), Is.EqualTo(new[] { Log }));
        });
    }

    [TestCase("report")]
    [TestCase("report", "read")]
    [TestCase("report", "list", "--reports")]
    [TestCase("report", "list", TheFirstReport)]
    [TestCase("report", "read", TheFirstReport, "--limit", "none")]
    [TestCase("report", "read", TheFirstReport, "--limit", "1")]
    [TestCase("report", "read", TheFirstReport, "--skip", "1")]
    [TestCase("report", "list", "--log-records", "1")]
    [TestCase("report", "read", TheFirstReport, TheSecondReport)]
    [TestCase("report", "the-cellar")]
    public void Report_GivenSomethingThatIsNoCommandLine_PrintsItsUsage(params string[] arguments)
    {
        var run = Run(arguments);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(UsageError));
            Assert.That(run.Error, Does.Contain("econ report"));
            Assert.That(run.Output, Is.Empty);
        });
    }

    // The text form, for whoever is reading it rather than parsing it: one line a report, under the total.
    [Test]
    public void ReportList_WithoutJson_PrintsTheTotalAndOneLineAReport()
    {
        AFinishedReport(TheFirstReport);

        var run = Run("report", "list", "--reports", _reports);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(run.Output, Does.StartWith("1 report"));
            Assert.That(run.Output, Does.Contain(TheFirstReport).And.Contain(TheError));
        });
    }

    /// <summary>
    /// The listing is newest first whichever kind each report is, and <c>--limit</c> and <c>--skip</c> page
    /// that order. A report's name starts with the word for its kind, so a listing ordered by the names
    /// would put every moment report after every crash report however long ago it was written
    /// (docs/formats/moment-report-file.md, "Reading one").
    /// </summary>
    [Test]
    public void ReportList_WithACrashNewerThanAMoment_PrintsTheCrashFirstAndPagesThatOrder()
    {
        AFinishedMomentReport(TheOlderMomentReport);
        AFinishedReport(TheSecondReport);

        var run = Run("report", "list", "--reports", _reports, "--json");
        var past = Run("report", "list", "--reports", _reports, "--limit", "1", "--skip", "1", "--json");

        using var listed = JsonDocument.Parse(run.Output);
        using var paged = JsonDocument.Parse(past.Output);
        var reports = listed.RootElement.GetProperty("shown");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(reports[0].GetProperty("id").GetString(), Is.EqualTo(TheSecondReport));
            Assert.That(reports[1].GetProperty("id").GetString(), Is.EqualTo(TheOlderMomentReport));
            Assert.That(past.ExitCode, Is.EqualTo(Ok), past.Error);
            Assert.That(
                paged.RootElement.GetProperty("shown")[0].GetProperty("id").GetString(),
                Is.EqualTo(TheOlderMomentReport),
                "the newest report was passed over, whichever kind it was");
        });
    }

    /// <summary>
    /// A moment the player asked a report of, listed beside a crash: both kinds sit in one reports folder
    /// and a reader of the listing is told which each is, what the player wrote and which ticks its picture
    /// and its save stand at (docs/formats/moment-report-file.md, "Reading one").
    /// </summary>
    [Test]
    public void ReportList_WithAMomentBesideACrash_SaysWhichKindEachIsWithTheNoteAndTheTicks()
    {
        AFinishedReport(TheFirstReport);
        AFinishedMomentReport(TheMomentReport);

        var run = Run("report", "list", "--reports", _reports, "--json");

        using var listed = JsonDocument.Parse(run.Output);
        var reports = listed.RootElement.GetProperty("shown");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(listed.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(reports[0].GetProperty("id").GetString(), Is.EqualTo(TheMomentReport));
            Assert.That(reports[0].GetProperty("kind").GetString(), Is.EqualTo("moment"));
            Assert.That(reports[0].GetProperty("note").GetString(),
                Is.EqualTo("the till jammed when I clicked twice"),
                "the first line of the note, with the whole of it in the report itself");
            Assert.That(reports[0].GetProperty("pictureTick").GetInt64(), Is.EqualTo(ThePictureTick));
            Assert.That(reports[0].GetProperty("saveTick").GetInt64(), Is.EqualTo(TheSaveTick));
            Assert.That(reports[0].GetProperty("game").GetString(), Is.EqualTo("the till 1.4.0"));
            Assert.That(reports[0].GetProperty("contentFingerprint").GetString(), Is.EqualTo("9f3ac1d2e4b60718"));
            Assert.That(reports[1].GetProperty("kind").GetString(), Is.EqualTo("crash"));
            Assert.That(reports[1].GetProperty("note").ValueKind, Is.EqualTo(JsonValueKind.Null),
                "a crash report holds no note: nobody typed one");
            Assert.That(reports[1].GetProperty("error").GetString(), Does.Contain(TheError));
        });
    }

    /// <summary>
    /// A note longer than a listing holds is cut to a preview, and never in the middle of a character: a
    /// note may hold anything the player could type, characters outside the basic plane among them
    /// (goal.md, "One ordinary bound action").
    /// </summary>
    [Test]
    public void ReportList_WithANoteLongerThanAPreview_CutsItWithoutSplittingACharacter()
    {
        AFinishedMomentReport(TheMomentReport, note: ALongNoteEndingInAnAstralCharacter);

        var run = Run("report", "list", "--reports", _reports, "--json");

        using var listed = JsonDocument.Parse(run.Output);
        var preview = listed.RootElement.GetProperty("shown")[0].GetProperty("note").GetString()!;
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(preview, Is.EqualTo(TheAsciiPartOfThatNote));
            Assert.That(char.IsSurrogate(preview[^1]), Is.False, "no half a character ends the preview");
        });
    }

    /// <summary>
    /// One moment report whole: the manifest word for word - the note as the player submitted it, the two
    /// ticks and how far apart they stand - the records of the run's log, and the picture and the save named
    /// by their paths and never printed (goal.md, "Agents find, list and read reports").
    /// </summary>
    [Test]
    public void ReportRead_ByTheIdOfAMomentReport_GivesTheWholeNoteTheTicksAndThePathsOfThePictureAndSave()
    {
        AFinishedMomentReport(TheMomentReport);

        var run = Run("report", "read", TheMomentReport, "--reports", _reports, "--json");

        using var read = JsonDocument.Parse(run.Output);
        var report = read.RootElement;
        var manifest = report.GetProperty("manifest");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(report.GetProperty("finished").GetBoolean(), Is.True);
            Assert.That(manifest.GetProperty("kind").GetString(), Is.EqualTo("moment"));
            Assert.That(manifest.GetProperty("note").GetString(), Is.EqualTo(TheNote),
                "the whole note, both its lines, exactly as it was submitted");
            Assert.That(manifest.GetProperty("picture").GetProperty("shownTick").GetInt64(),
                Is.EqualTo(ThePictureTick));
            Assert.That(manifest.GetProperty("save").GetProperty("tick").GetInt64(), Is.EqualTo(TheSaveTick));
            Assert.That(manifest.GetProperty("save").GetProperty("ticksAfterThePicture").GetInt64(),
                Is.EqualTo(TheSaveTick - ThePictureTick));
            Assert.That(
                report.GetProperty("recentLog").GetProperty("shown")[0].GetProperty("tick").GetInt64(),
                Is.EqualTo(1),
                "the log beside the manifest, read as records");
            Assert.That(ArtifactsIn(report), Is.EqualTo(new[] { Log, Picture, Save }));
            Assert.That(
                PathsIn(report),
                Has.All.StartsWith(Path.Combine(_reports, TheMomentReport)),
                "the picture and the save are named by their paths and never printed");
        });
    }

    /// <summary>
    /// The one line a listing gives a moment is the note the player typed, and - for a moment he submitted
    /// with nothing typed, which the box allows - a line saying it was a moment all the same, so that it
    /// never reads as a crash report with an error nobody named.
    /// </summary>
    [TestCase("the till jammed when I clicked twice", "the till jammed when I clicked twice")]
    [TestCase("", "a moment, with no note typed")]
    public void ReportList_AsTextWithAMomentReport_NamesTheMomentAndTheNoteThePlayerTyped(
        string note, string said)
    {
        AFinishedMomentReport(TheMomentReport, note);

        var run = Run("report", "list", "--reports", _reports);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(run.Output, Does.Contain(TheMomentReport));
            Assert.That(run.Output, Does.Contain(said));
            Assert.That(run.Output, Does.Not.Contain("an error the report does not name"));
        });
    }

    /// <summary>Three records of a run's own log, as the engine's log writer writes them: JSON a line.</summary>
    private static string TheRunsLog =>
        string.Join('\n', Enumerable.Range(1, 3).Select(static tick =>
            FormattableString.Invariant($$"""{"tick":{{tick}},"message":"the till posted a sale"}""")))
        + '\n';

    private static string[] ArtifactsIn(JsonElement report) =>
        [.. report.GetProperty("artifacts").EnumerateArray()
            .Select(static artifact => artifact.GetProperty("name").GetString()!)
            .Order(StringComparer.Ordinal)];

    private static string[] PathsIn(JsonElement report) =>
        [.. report.GetProperty("artifacts").EnumerateArray()
            .Select(static artifact => artifact.GetProperty("path").GetString()!)];

    private string AFolderFor(string id) =>
        Directory.CreateDirectory(Path.Combine(_reports, id)).FullName;

    /// <summary>
    /// A report as a crash leaves it: the manifest, the run's own log beside it and the commands it was
    /// recording. Written by hand, because what writes one is the engine's own and is tested where it lives;
    /// what is tested here is the reading (EconReportProcessTests reads the report of a real crash).
    /// </summary>
    private string AFinishedReport(string id)
    {
        var folder = AFolderFor(id);
        File.WriteAllText(Path.Combine(folder, Log), TheRunsLog);
        File.WriteAllText(Path.Combine(folder, Commands), "the commands the run recorded");
        File.WriteAllText(Path.Combine(folder, Manifest), $$"""
            {
              "formatVersion": {{Reports.ReportOnDisk.FormatVersionOf(Reports.ReportKind.Crash)}},
              "uncleanExit": false,
              "engine": { "name": "Economicon", "version": "0.1.0" },
              "game": "the till 1.4.0",
              "mods": [ { "id": "{{TheMod}}", "version": "1.4.0" } ],
              "packs": [],
              "contentFingerprint": null,
              "machine": { "system": "Windows", "processor": "8 logical processors" },
              "lastGoodSave": "<home>/saves/harvest.esav",
              "thread": "frame",
              "tick": 7,
              "recentLog": { "file": "{{Log}}", "firstLine": 1, "lastLine": 3, "linesNotKept": 0 },
              "commandLog": { "file": "{{Commands}}", "bytes": 29 },
              "error": {
                "type": "System.InvalidOperationException",
                "message": "{{TheError}}",
                "stack": "   at TestThrows.Till.Open()",
                "inner": [ { "type": "System.IO.IOException", "message": "{{TheInnerError}}", "stack": null } ]
              },
              "modThatRaisedIt": { "id": "{{TheMod}}", "version": "1.4.0", "module": "{{TheMod}}:jamming-till" },
              "modsInTheStack": [ { "id": "{{TheMod}}", "version": "1.4.0", "module": "{{TheMod}}:jamming-till" } ],
              "modLines": []
            }
            """);
        return folder;
    }

    /// <summary>
    /// The report a start writes for a run that did not end: no error, no thread and no tick, because that
    /// process is gone and nobody caught anything (CrashManifest.RenderForARunThatDidNotEnd).
    /// </summary>
    private string AReportOfARunThatDidNotEnd(string id)
    {
        var folder = AFolderFor(id);
        File.WriteAllText(Path.Combine(folder, Manifest), $$"""
            {
              "formatVersion": {{Reports.ReportOnDisk.FormatVersionOf(Reports.ReportKind.Crash)}},
              "uncleanExit": true,
              "engine": { "name": "Economicon", "version": "0.1.0" },
              "game": "the till 1.4.0",
              "mods": [],
              "packs": [],
              "contentFingerprint": null,
              "machine": { "system": "Windows" },
              "lastGoodSave": "<home>/saves/harvest.esav",
              "thread": null,
              "tick": null,
              "recentLog": null,
              "commandLog": null,
              "error": null,
              "modThatRaisedIt": null,
              "modsInTheStack": [],
              "modLines": []
            }
            """);
        return folder;
    }

    /// <summary>
    /// A complete moment report as a press leaves it: the manifest, the picture of the frame the player was
    /// looking at, the save of the state behind it and the run's recent log. Written by hand for the same
    /// reason the crash report above is - what writes one is the engine's own and is tested where it lives;
    /// what is tested here is the reading (EconMomentReportProcessTests reads reports the engine wrote).
    /// </summary>
    private string AFinishedMomentReport(string id, string? note = null)
    {
        var folder = AFolderFor(id);
        File.WriteAllText(Path.Combine(folder, Log), TheRunsLog);
        File.WriteAllText(Path.Combine(folder, Picture), "not a picture, and never read as one");
        File.WriteAllText(Path.Combine(folder, Save), "not a save, and never read as one");
        File.WriteAllText(Path.Combine(folder, MomentManifestFile), $$"""
            {
              "formatVersion": {{Reports.ReportOnDisk.FormatVersionOf(Reports.ReportKind.Moment)}},
              "kind": "moment",
              "engine": { "name": "Economicon", "build": "0.1.0" },
              "game": "the till 1.4.0",
              "mods": [ { "id": "{{TheMod}}", "version": "1.4.0" } ],
              "packs": [ { "id": "sample", "version": "1.0.0" } ],
              "contentFingerprint": "9f3ac1d2e4b60718",
              "machine": { "system": "Windows", "processor": "8 logical processors" },
              "note": {{AsAJsonString(note ?? TheNote)}},
              "picture": { "file": "{{Picture}}", "bytes": 36, "notWritten": null, "frame": 91,
                           "shownTick": {{ThePictureTick}}, "views": [] },
              "save": { "file": "{{Save}}", "bytes": 33, "notWritten": null, "tick": {{TheSaveTick}},
                        "ticksAfterThePicture": {{TheSaveTick - ThePictureTick}} },
              "recentLog": { "file": "{{Log}}", "bytes": 120, "notWritten": null,
                             "firstLine": 1, "lastLine": 3, "linesNotKept": 0 }
            }
            """);
        return folder;
    }

    /// <summary>
    /// <paramref name="note"/> as a JSON string, written by the writer the engine writes a manifest with:
    /// a note holds line breaks and characters outside the basic plane, and a test that writes a manifest
    /// by hand must escape them as the engine does.
    /// </summary>
    private static string AsAJsonString(string note)
    {
        using var written = new MemoryStream();
        using (var json = new Utf8JsonWriter(written))
        {
            json.WriteStringValue(note);
        }

        return Encoding.UTF8.GetString(written.ToArray());
    }

    private static (int ExitCode, string Output, string Error) Run(params string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error, TimeProvider.System);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}
