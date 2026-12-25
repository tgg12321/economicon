// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// The folder a moment report leaves behind: the picture, the save and the log the player's moment was
/// collected into, the note typed with them, and the manifest that says what each of them came to. A moment
/// report sits in the same folder as a crash report and reads like one, but its own name says it was asked
/// for and not crashed into (goal.md, "Reports are portable and completion is unambiguous").
/// </summary>
public class MomentReportTests
{
    private static readonly RunFacts ARunOfTheTill = new()
    {
        Game = "the till 1.4.0",
        Packs = [new VersionedId("sample", "1.0.0")],
        Mods = [new VersionedId("testmod", "2.0.0")],
        ContentFingerprint = "9f3ac1d2e4b60718",
    };

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-moment-report-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    /// <summary>
    /// A moment report's own id, which is its folder's name: the same stamp and random digits a crash
    /// report's name carries, behind a word that says which kind it is, so that no listing has to open a
    /// report to know what brought it about.
    /// </summary>
    [Test]
    public void Begun_MakesAFolderOfItsOwn_NamedForAMomentAndNotForACrash()
    {
        var report = MomentReport.Begun(_reports, AClockAt(2026, 12, 25));

        Assert.Multiple(() =>
        {
            Assert.That(Directory.Exists(report.Folder), Is.True, report.Folder);
            Assert.That(report.Id, Does.StartWith("moment-20261225-"));
            Assert.That(Path.GetFileName(report.Folder), Is.EqualTo(report.Id));
            Assert.That(
                MomentReport.Begun(_reports, AClockAt(2026, 12, 25)).Id,
                Is.Not.EqualTo(report.Id),
                "two reports of one second still get folders of their own");
        });
    }

    /// <summary>
    /// The manifest is written last, after the picture, the save and the log are closed, so that a folder
    /// holding one is a report that was finished and a folder without one is not a report to list.
    /// </summary>
    [Test]
    public void Finish_WritesTheManifestAfterTheEvidence_SoAFolderHoldingOneIsAFinishedReport()
    {
        var report = MomentReport.Begun(_reports, AClockAt(2026, 12, 25));
        File.WriteAllText(report.Picture, "a picture");
        var beforeTheManifest = File.Exists(Path.Combine(report.Folder, MomentReport.FileName));

        report.Finish(AMoment() with { Picture = new PictureOfTheMoment(91, 7, [], NotWritten: null) });

        Assert.Multiple(() =>
        {
            Assert.That(beforeTheManifest, Is.False, "no manifest until the evidence is closed");
            Assert.That(File.Exists(Path.Combine(report.Folder, MomentReport.FileName)), Is.True);
        });
    }

    /// <summary>
    /// Half a manifest must never stay: a folder holding one is a finished report, so a reader would read a
    /// report that was never written. The caller is told the report failed either way.
    /// </summary>
    [Test]
    public void Finish_WithAManifestThatCannotBeWritten_LeavesNoManifestBehind()
    {
        var report = MomentReport.Begun(
            _reports, AClockAt(2026, 12, 25), path => new AFullDisk(File.Create(path)));

        Assert.Multiple(() =>
        {
            Assert.That(() => report.Finish(AMoment()), Throws.InstanceOf<IOException>());
            Assert.That(File.Exists(Path.Combine(report.Folder, MomentReport.FileName)), Is.False);
        });
    }

    [Test]
    public void Finish_SaysWhichKindOfReportItIs_WhichEngineWroteItAndWhatTheRunHadLoaded()
    {
        var report = AReportOf(AMoment());

        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("formatVersion").GetInt32(), Is.EqualTo(1));
            Assert.That(report.GetProperty("kind").GetString(), Is.EqualTo("moment"));
            Assert.That(report.GetProperty("engine").GetProperty("name").GetString(), Is.EqualTo("Economicon"));
            Assert.That(report.GetProperty("game").GetString(), Is.EqualTo("the till 1.4.0"));
            Assert.That(report.GetProperty("contentFingerprint").GetString(), Is.EqualTo("9f3ac1d2e4b60718"));
            Assert.That(
                report.GetProperty("packs")[0].GetProperty("id").GetString(),
                Is.EqualTo("sample"),
                "the packs in the order the run loaded them");
            Assert.That(report.GetProperty("mods")[0].GetProperty("version").GetString(), Is.EqualTo("2.0.0"));
        });
    }

    /// <summary>
    /// Every file a report names is named beside the manifest and never by a path of the machine it was
    /// written on, which is what lets the folder be carried off whole.
    /// </summary>
    [Test]
    public void Finish_NamesEveryArtifactBesideTheManifest_AndByNoPathOfThisMachine()
    {
        var report = AReportOf(ACompleteMoment(), AllTheEvidence);

        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("picture").GetProperty("file").GetString(), Is.EqualTo("picture.png"));
            Assert.That(report.GetProperty("save").GetProperty("file").GetString(), Is.EqualTo("save.esav"));
            Assert.That(report.GetProperty("recentLog").GetProperty("file").GetString(), Is.EqualTo("log.jsonl"));
            Assert.That(
                report.GetProperty("picture").GetProperty("bytes").GetInt64(),
                Is.EqualTo(new FileInfo(Path.Combine(_reports, TheOnlyReport(), "picture.png")).Length),
                "what a report says about its own files is what a reader finds in them");
        });
    }

    /// <summary>
    /// The picture is of a frame the window had already shown and the save is of a tick the simulation
    /// reached afterwards, so a report that named one tick would be labelling the save as the state drawn.
    /// Both are named, and apart (goal.md, "Each completed report contains the evidence for its moment").
    /// </summary>
    [Test]
    public void Finish_NamesThePicturesFrameAndTheTickItShowed_ApartFromTheSavesOwnTick()
    {
        var report = AReportOf(ACompleteMoment(), AllTheEvidence);

        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("picture").GetProperty("frame").GetInt64(), Is.EqualTo(91));
            Assert.That(report.GetProperty("picture").GetProperty("shownTick").GetInt64(), Is.EqualTo(7));
            Assert.That(report.GetProperty("save").GetProperty("tick").GetInt64(), Is.EqualTo(9));
        });
    }

    [Test]
    public void Finish_NamesTheLogLinesItKept_AndHowManyFellOffTheFront()
    {
        var report = AReportOf(ACompleteMoment(), AllTheEvidence);

        var log = report.GetProperty("recentLog");
        Assert.Multiple(() =>
        {
            Assert.That(log.GetProperty("firstLine").GetInt64(), Is.EqualTo(912));
            Assert.That(log.GetProperty("lastLine").GetInt64(), Is.EqualTo(4096));
            Assert.That(log.GetProperty("linesNotKept").GetInt64(), Is.EqualTo(5));
        });
    }

    /// <summary>
    /// A piece of evidence that never came costs its own line of the manifest and never the report: the
    /// manifest says why rather than naming a file a reader would go looking for.
    /// </summary>
    [Test]
    public void Finish_WithEvidenceThatNeverCame_SaysWhyRatherThanNamingAFileThatIsNotThere()
    {
        var report = AReportOf(AMoment() with
        {
            Picture = new PictureOfTheMoment(Frame: 0, ShownTick: null, Views: [], "the window had drawn no frame"),
            Save = null,
        });

        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("picture").GetProperty("file").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(
                report.GetProperty("picture").GetProperty("notWritten").GetString(),
                Is.EqualTo("the window had drawn no frame"));
            Assert.That(
                report.GetProperty("save").ValueKind,
                Is.EqualTo(JsonValueKind.Null),
                "a moment nothing was saved of holds no save at all");
            Assert.That(report.GetProperty("recentLog").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    /// <summary>
    /// A frame draws every open view, and two of them may stand at different publications, so the one tick
    /// they agreed on is not the whole of what the picture shows. The manifest names each view the picture
    /// drew, and says how far the save's own tick is ahead of what was drawn, which is what stops a reader
    /// taking the save for the state in the picture (goal.md, "Each completed report contains the evidence").
    /// </summary>
    [Test]
    public void Finish_NamesTheViewsThePictureDrew_AndHowFarTheSaveIsAheadOfWhatWasDrawn()
    {
        var report = AReportOf(ACompleteMoment(), AllTheEvidence);

        var views = report.GetProperty("picture").GetProperty("views");
        Assert.Multiple(() =>
        {
            Assert.That(views[0].GetProperty("id").GetString(), Is.EqualTo("sample:world"));
            Assert.That(views[0].GetProperty("shownTick").GetInt64(), Is.EqualTo(7));
            Assert.That(views[1].GetProperty("id").GetString(), Is.EqualTo("sample:tools"));
            Assert.That(
                views[1].GetProperty("shownTick").ValueKind,
                Is.EqualTo(JsonValueKind.Null),
                "a view that drew no publication of its own still drew the picture");
            Assert.That(
                report.GetProperty("save").GetProperty("ticksAfterThePicture").GetInt64(),
                Is.EqualTo(2),
                "the save stands two ticks past the publication the picture drew");
        });
    }

    /// <summary>
    /// Where the picture drew no publication at all there is no distance to name: a reader is told the save's
    /// own tick and nothing it could read as the state drawn.
    /// </summary>
    [Test]
    public void Finish_WithAPictureThatDrewNoPublication_NamesNoDistanceBetweenItAndTheSave()
    {
        var report = AReportOf(
            ACompleteMoment() with { Picture = new PictureOfTheMoment(91, ShownTick: null, [], null) },
            AllTheEvidence);

        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("save").GetProperty("tick").GetInt64(), Is.EqualTo(9));
            Assert.That(
                report.GetProperty("save").GetProperty("ticksAfterThePicture").ValueKind,
                Is.EqualTo(JsonValueKind.Null));
        });
    }

    /// <summary>
    /// The note is the one thing in a report the player wrote, and the only thing an agent reading it cannot
    /// get anywhere else, so it is kept exactly as it was submitted - every line break, every character
    /// outside the basic plane - and never trimmed or reflowed.
    /// </summary>
    [Test]
    public void Finish_KeepsTheNoteExactlyAsItWasSubmitted()
    {
        const string typed = "  the till jammed when I \U0001F600 clicked twice\nand the price went to 0  ";

        var report = AReportOf(AMoment() with { Note = typed });

        Assert.That(report.GetProperty("note").GetString(), Is.EqualTo(typed));
    }

    /// <summary>
    /// The note box holds no more than this, so a longer note is a caller that bounded nothing: the report
    /// refuses it and names the limit rather than writing a note the player cannot have typed.
    /// </summary>
    [Test]
    public void Finish_WithANoteLongerThanTheLimit_RefusesItAndNamesTheLimit()
    {
        var report = MomentReport.Begun(_reports, AClockAt(2026, 12, 25));
        var tooLong = new string('x', MomentReport.MostNoteCharacters + 1);

        var refused = Assert.Throws<ArgumentException>(() => report.Finish(AMoment() with { Note = tooLong }));

        Assert.Multiple(() =>
        {
            Assert.That(
                refused.Message,
                Does.Contain(MomentReport.MostNoteCharacters.ToString(CultureInfo.InvariantCulture)));
            Assert.That(
                File.Exists(Path.Combine(report.Folder, MomentReport.FileName)),
                Is.False,
                "a refused note leaves no finished report");
        });
    }

    /// <summary>
    /// A player types what is in front of him, which is sometimes the folder a save is in or the name he is
    /// signed in as. The note goes through the same filter as every other piece of text a report holds.
    /// </summary>
    [Test]
    public void Finish_PutsNoPrivateTextInTheNote()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        var report = AReportOf(AMoment() with { Note = $"I had just loaded {home}/saves/harvest.esav" });

        Assert.That(
            report.GetProperty("note").GetString(),
            Is.EqualTo($"I had just loaded {PrivateText.HomeFolder}/saves/harvest.esav"));
    }

    /// <summary>
    /// A report is written to be sent on: copied anywhere, every file it names is still beside its manifest
    /// and reads the same, because nothing in it is a path of the machine it came from.
    /// </summary>
    [Test]
    public void ABundleCopiedSomewhereElse_ReadsTheSameAndStillNamesItsOwnFiles()
    {
        var report = AReportOf(ACompleteMoment(), AllTheEvidence);
        var from = Path.Combine(_reports, TheOnlyReport());
        var to = Path.Combine(_reports, "the moment I sent on");
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }

        var copied = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(to, MomentReport.FileName))).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(copied.GetRawText(), Is.EqualTo(report.GetRawText()));
            Assert.That(
                File.Exists(Path.Combine(to, copied.GetProperty("picture").GetProperty("file").GetString()!)),
                Is.True,
                "the picture the copy names is beside the copy's own manifest");
        });
    }

    /// <summary>A moment with nothing collected for it yet: the note and what the run had loaded.</summary>
    private static MomentEvidence AMoment() => new() { Note = "the till jammed", Run = ARunOfTheTill };

    /// <summary>A moment every piece of evidence reached: a picture, a save and the log beside them.</summary>
    private static MomentEvidence ACompleteMoment() => AMoment() with
    {
        Picture = new PictureOfTheMoment(
            Frame: 91,
            ShownTick: 7,
            Views: [new ViewInThePicture(new NamespacedId("sample:world"), 7),
                    new ViewInThePicture(new NamespacedId("sample:tools"), null)],
            NotWritten: null),
        Save = new SaveOfTheMoment(Tick: 9, NotWritten: null),
        RecentLog = new RecentLogCopy(new RecentLinesKept(912, 4096, LinesNotKept: 5), NotWritten: null),
    };

    private static StandingClock AClockAt(int year, int month, int day) =>
        new(new DateTimeOffset(year, month, day, 10, 15, 30, TimeSpan.Zero));

    /// <summary>The files a collector writes into the folder before the manifest finishes the report.</summary>
    private static void AllTheEvidence(MomentReport report)
    {
        File.WriteAllText(report.Picture, "a picture of the moment");
        File.WriteAllText(report.Save, "the world at the tick");
        File.WriteAllText(report.Log, """{"message":"the till jammed"}""");
    }

    private string TheOnlyReport() =>
        Path.GetFileName(Directory.GetDirectories(_reports).Single());

    /// <summary>The manifest of a report written from <paramref name="evidence"/>, read back as JSON.</summary>
    private JsonElement AReportOf(MomentEvidence evidence, Action<MomentReport>? collected = null)
    {
        var report = MomentReport.Begun(_reports, AClockAt(2026, 12, 25));
        collected?.Invoke(report);
        report.Finish(evidence);
        return JsonDocument.Parse(File.ReadAllBytes(Path.Combine(report.Folder, MomentReport.FileName)))
            .RootElement;
    }
}
