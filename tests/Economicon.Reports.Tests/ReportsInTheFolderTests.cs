// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// How many reports a folder keeps. Reports are never written over and a game may crash many times, so a
/// start removes the oldest beyond the number kept (goal.md, "Private by default"). It removes only folders
/// this engine wrote: a reports folder may be one a game pointed somewhere of its own, and whatever else is
/// in it is counted and left where it is.
/// </summary>
public class ReportsInTheFolderTests
{
    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-reports-kept-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    [Test]
    public void Install_WithMoreReportsThanAreKept_RemovesTheOldestAndNoOthers()
    {
        var folders = ReportsLeftByEarlierRuns(ReportsInTheFolder.HowManyAreKept + 3);

        using var guard = AGuard();

        Assert.Multiple(() =>
        {
            Assert.That(folders.Take(3).Where(Directory.Exists), Is.Empty, "the three oldest went");
            Assert.That(
                folders.Skip(3).Where(folder => !Directory.Exists(folder)),
                Is.Empty,
                "and every newer one stayed");
            Assert.That(guard.Reports.Removed, Is.EqualTo(3));
            Assert.That(guard.Reports.Kept, Is.EqualTo(ReportsInTheFolder.HowManyAreKept));
        });
    }

    [Test]
    public void Install_WithFewerReportsThanAreKept_RemovesNone()
    {
        var folders = ReportsLeftByEarlierRuns(ReportsInTheFolder.HowManyAreKept);

        using var guard = AGuard();

        Assert.Multiple(() =>
        {
            Assert.That(folders.Where(folder => !Directory.Exists(folder)), Is.Empty);
            Assert.That(guard.Reports.Removed, Is.Zero);
        });
    }

    /// <summary>
    /// A folder this engine did not write is not this engine's to remove, however many reports there are: a
    /// game may point its reports at a folder it keeps other things in, and a report folder of a shape a
    /// later build writes must outlive a start by an earlier one.
    /// </summary>
    [Test]
    public void Install_WithSomethingInTheFolderTheEngineDidNotWrite_CountsItAndLeavesItAlone()
    {
        ReportsLeftByEarlierRuns(ReportsInTheFolder.HowManyAreKept + 3);
        var somebodyElses = Directory.CreateDirectory(Path.Combine(_reports, "notes-on-the-crashes")).FullName;
        var aFileBesideThem = Path.Combine(_reports, "read-me-first.txt");
        File.WriteAllText(aFileBesideThem, "what the crashes were about");

        using var guard = AGuard();

        Assert.Multiple(() =>
        {
            Assert.That(Directory.Exists(somebodyElses), Is.True);
            Assert.That(File.Exists(aFileBesideThem), Is.True);
            Assert.That(guard.Reports.NotTheEngines, Is.EqualTo(2));
            Assert.That(guard.Reports.Removed, Is.EqualTo(3), "the oldest reports still went");
        });
    }

    /// <summary>
    /// The marker a run leaves is the engine's own working file, not something somebody else put in the
    /// folder: a start after a crash finds one naming the report that run wrote, and saying it was not the
    /// engine's would send a reader looking for whoever left it.
    /// </summary>
    [Test]
    public void Install_WhereARunLeftItsMarker_CountsItAsNoneOfWhatTheEngineDidNotWrite()
    {
        var marker = Path.Combine(_reports, RunMarkerFile.Prefix + "4096-0a1b2c" + RunMarkerFile.Extension);
        File.WriteAllText(marker, "{}");

        using var guard = AGuard();

        Assert.Multiple(() =>
        {
            Assert.That(guard.Reports.NotTheEngines, Is.Zero);
            Assert.That(File.Exists(marker), Is.True);
        });
    }

    /// <summary>
    /// The reports of runs before this one, oldest first, named as a report folder of <paramref name="kind"/>
    /// written on <paramref name="day"/> is named. One holds a manifest and one does not: a run that died
    /// before it could finish its report left a folder of this engine's all the same, and that is litter
    /// worth removing.
    /// </summary>
    private List<string> ReportsLeftByEarlierRuns(
        int howMany, ReportKind kind = ReportKind.Crash, string day = "20261201")
    {
        var manifest = kind is ReportKind.Moment ? MomentReport.FileName : CrashReport.FileName;
        var folders = new List<string>(howMany);
        for (var which = 0; which < howMany; which++)
        {
            var stamped = FormattableString.Invariant(
                $"{ReportOnDisk.WordFor(kind)}-{day}-{which:000000}-0a1b2c");
            var folder = Directory.CreateDirectory(Path.Combine(_reports, stamped)).FullName;
            folders.Add(folder);
            if (which % 2 == 0)
            {
                File.WriteAllText(Path.Combine(folder, manifest), "{}");
            }
        }

        return folders;
    }

    /// <summary>
    /// The reports kept are the ones written most recently, whichever kind each is. A report's name starts
    /// with the word for its kind, so sorting the names groups the kinds instead of ordering them by time:
    /// a folder a player has asked many moments of would lose its newest crash reports, and A3 told the
    /// owner the newest twenty of either kind are kept (questions.md).
    /// </summary>
    [Test]
    public void Install_WithOldMomentReportsAndNewerCrashReports_KeepsTheCrashesAndRemovesTheOldestMoments()
    {
        var moments = ReportsLeftByEarlierRuns(ReportsInTheFolder.HowManyAreKept, ReportKind.Moment);
        var crashes = ReportsLeftByEarlierRuns(3, ReportKind.Crash, day: "20261202");

        using var guard = AGuard();

        Assert.Multiple(() =>
        {
            Assert.That(
                crashes.Where(folder => !Directory.Exists(folder)), Is.Empty, "every newer crash report stayed");
            Assert.That(moments.Take(3).Where(Directory.Exists), Is.Empty, "the three oldest moments went");
            Assert.That(moments.Skip(3).Where(folder => !Directory.Exists(folder)), Is.Empty);
            Assert.That(guard.Reports.Removed, Is.EqualTo(3));
            Assert.That(guard.Reports.Kept, Is.EqualTo(ReportsInTheFolder.HowManyAreKept));
        });
    }

    private CrashGuard AGuard() => CrashGuard.Install(_reports, TimeProvider.System, () => 0);
}
