// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// The reports a folder holds, as a reader of them finds them: whoever reads a crash report comes along
/// after the run that wrote it, with nothing but the folder (goal.md, "Agents can read them"). A folder this
/// engine did not write is not a report, and a report folder carried off somewhere else is still one.
/// </summary>
public class ReportOnDiskTests
{
    private static readonly string[] TheOneReportsName = ["crash-20261201-000000-0a1b2c"];

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-reports-read-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    /// <summary>
    /// Newest first: whoever opens a crash report has almost always just crashed, so the report of that
    /// crash is the one to hand. The order is the folder names' own, reversed, and so the same on every
    /// machine and in every culture.
    /// </summary>
    [Test]
    public void In_WithTheReportsOfSeveralRuns_AnswersTheNewestFirst()
    {
        var folders = ReportsLeftByEarlierRuns(3);

        var found = ReportOnDisk.In(_reports);

        Assert.That(found.Select(report => report.Folder), Is.EqualTo(folders.AsEnumerable().Reverse()));
    }

    /// <summary>
    /// Newest first whichever kind each report is. A report's name starts with the word for its kind, so
    /// sorting the names would put every moment report after every crash report however long ago it was
    /// written; the stamp is the order and the word only breaks a tie
    /// (docs/formats/moment-report-file.md).
    /// </summary>
    [Test]
    public void In_WithACrashNewerThanAMoment_AnswersTheCrashFirst()
    {
        var moment = Directory.CreateDirectory(
            Path.Combine(_reports, "moment-20261201-000000-0a1b2c")).FullName;
        var crash = Directory.CreateDirectory(
            Path.Combine(_reports, "crash-20261225-101530-0a1b2c")).FullName;

        var found = ReportOnDisk.In(_reports);

        Assert.That(found.Select(report => report.Folder), Is.EqualTo(new[] { crash, moment }));
    }

    [Test]
    public void In_WithAFolderThisEngineDidNotWrite_LeavesItOut()
    {
        ReportsLeftByEarlierRuns(1);
        Directory.CreateDirectory(Path.Combine(_reports, "notes-on-the-crashes"));
        File.WriteAllText(Path.Combine(_reports, "read-me-first.txt"), "what the crashes were about");

        var found = ReportOnDisk.In(_reports);

        Assert.That(found.Select(report => report.Id), Is.EqualTo(TheOneReportsName));
    }

    // A game that has never crashed has no reports folder at all, which is the usual case and no error.
    [Test]
    public void In_WithNoReportsFolderAtAll_AnswersNone()
    {
        var found = ReportOnDisk.In(Path.Combine(_reports, "a folder no run ever wrote"));

        Assert.That(found, Is.Empty);
    }

    [Test]
    public void Named_WithTheIdOfAReport_AnswersWhereItIsAndWhenItWasWritten()
    {
        var folder = ReportsLeftByEarlierRuns(1)[0];

        var found = ReportOnDisk.Named(_reports, "crash-20261201-000000-0a1b2c");

        Assert.Multiple(() =>
        {
            Assert.That(found?.Folder, Is.EqualTo(folder));
            Assert.That(found?.Manifest, Is.EqualTo(Path.Combine(folder, CrashReport.FileName)));
            Assert.That(
                found?.Written,
                Is.EqualTo(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)),
                "the stamp in a report's own name is the time it was written");
        });
    }

    [Test]
    public void Named_WithAnIdNoReportOfThisEngineCouldHave_AnswersNone()
    {
        ReportsLeftByEarlierRuns(1);

        Assert.Multiple(() =>
        {
            Assert.That(ReportOnDisk.Named(_reports, "crash-20261201-000001-0a1b2c"), Is.Null, "no such report");
            Assert.That(ReportOnDisk.Named(_reports, "notes-on-the-crashes"), Is.Null, "not a report's name");
            Assert.That(
                ReportOnDisk.Named(_reports, Path.Combine("..", "crash-20261201-000000-0a1b2c")),
                Is.Null,
                "and no path out of the reports folder is an id");
        });
    }

    /// <summary>
    /// A report is meant to be carried off: the owner sends one on, or moves it beside the save it names. A
    /// reader given the folder itself reads it wherever it is, by whatever name it now has.
    /// </summary>
    [Test]
    public void At_WithAReportFolderMovedSomewhereElse_AnswersItByTheNameItHasThere()
    {
        var folder = ReportsLeftByEarlierRuns(1)[0];
        var moved = Path.Combine(_reports, "the crash I sent on");
        Directory.Move(folder, moved);

        var found = ReportOnDisk.At(moved);

        Assert.Multiple(() =>
        {
            Assert.That(found?.Id, Is.EqualTo("the crash I sent on"));
            Assert.That(found?.Folder, Is.EqualTo(moved));
            Assert.That(found?.Written, Is.Null, "a folder named by hand says nothing about when it was written");
        });
    }

    /// <summary>
    /// A folder name a shell completed, which ends in a separator. Whoever reads a report names its folder
    /// by hand or by pasting what another tool printed, and both leave that separator on the end.
    /// </summary>
    [Test]
    public void NamedOrAt_WithTheSeparatorAFolderNameMayEndWith_StillAnswersThatReport()
    {
        var folder = ReportsLeftByEarlierRuns(1)[0];

        Assert.Multiple(() =>
        {
            Assert.That(
                ReportOnDisk.Named(_reports, TheOneReportsName[0] + Path.DirectorySeparatorChar)?.Folder,
                Is.EqualTo(folder));
            Assert.That(
                ReportOnDisk.At(folder + Path.AltDirectorySeparatorChar)?.Id,
                Is.EqualTo(TheOneReportsName[0]));
        });
    }

    /// <summary>
    /// A moment report and a crash report sit in one folder and are read the same way, but each names its
    /// own manifest: a reader knows which it has from the folder's name alone, without opening it.
    /// </summary>
    [Test]
    public void In_WithAMomentReportBesideACrashReport_TellsThemApartByTheirNamesAlone()
    {
        ReportsLeftByEarlierRuns(1);
        var moment = Directory.CreateDirectory(
            Path.Combine(_reports, "moment-20261225-101530-0a1b2c")).FullName;
        File.WriteAllText(Path.Combine(moment, MomentReport.FileName), "{}");

        var found = ReportOnDisk.In(_reports);

        Assert.Multiple(() =>
        {
            Assert.That(found.Select(report => report.Kind), Is.EqualTo(new[] { ReportKind.Moment, ReportKind.Crash }));
            Assert.That(found[0].Manifest, Is.EqualTo(Path.Combine(moment, MomentReport.FileName)));
            Assert.That(found[1].Manifest, Is.EqualTo(Path.Combine(found[1].Folder, CrashReport.FileName)));
            Assert.That(
                found[0].Written,
                Is.EqualTo(new DateTimeOffset(2026, 12, 25, 10, 15, 30, TimeSpan.Zero)),
                "a moment report's name carries the same stamp a crash report's does");
        });
    }

    /// <summary>
    /// A report folder renamed by whoever carried it off says nothing about itself from the outside, so the
    /// manifest inside it is what names its kind. A folder holding neither manifest was never a report.
    /// </summary>
    [Test]
    public void At_WithAReportRenamedByHand_ReadsItsKindFromTheManifestInsideIt()
    {
        var moment = Directory.CreateDirectory(Path.Combine(_reports, "the moment I sent on")).FullName;
        File.WriteAllText(Path.Combine(moment, MomentReport.FileName), "{}");
        var nothing = Directory.CreateDirectory(Path.Combine(_reports, "notes on the crashes")).FullName;

        Assert.Multiple(() =>
        {
            Assert.That(ReportOnDisk.At(moment)?.Kind, Is.EqualTo(ReportKind.Moment));
            Assert.That(ReportOnDisk.At(moment)?.Manifest, Is.EqualTo(Path.Combine(moment, MomentReport.FileName)));
            Assert.That(ReportOnDisk.At(nothing)?.Kind, Is.Null);
            Assert.That(
                ReportOnDisk.At(nothing)?.Manifest,
                Is.Null,
                "a folder that holds no manifest of either kind names none");
        });
    }

    [Test]
    public void At_WithAFolderThatIsNotThere_AnswersNone() =>
        Assert.That(ReportOnDisk.At(Path.Combine(_reports, "no report of any run")), Is.Null);

    /// <summary>
    /// The reports of runs before this one, oldest first, named as this engine names a report folder, each
    /// holding the manifest a finished report holds.
    /// </summary>
    private List<string> ReportsLeftByEarlierRuns(int howMany)
    {
        var folders = new List<string>(howMany);
        for (var which = 0; which < howMany; which++)
        {
            var stamped = FormattableString.Invariant($"crash-20261201-{which:000000}-0a1b2c");
            var folder = Directory.CreateDirectory(Path.Combine(_reports, stamped)).FullName;
            folders.Add(folder);
            File.WriteAllText(Path.Combine(folder, CrashReport.FileName), "{}");
        }

        return folders;
    }
}
