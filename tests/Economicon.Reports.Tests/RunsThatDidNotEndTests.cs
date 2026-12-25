// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// What a start makes of the markers it finds: a report for each run that did not end properly, nothing at
/// all for the runs that are still going, and a line about every marker it left alone. A real process killed
/// by its own test is in <c>Economicon.Quality.Tests.CrashSmokeTests</c>; here the markers of runs that are
/// gone are written by hand, which is the only way to have one without ending a process.
/// </summary>
public class RunsThatDidNotEndTests
{
    private const string TheLog = """
        {"tick":1,"message":"the till opened"}
        {"tick":2,"message":"the till took a coin"}

        """;

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-did-not-end-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    /// <summary>
    /// The whole of it: a run that was killed left a marker, and the next start turns it into a report of
    /// what that run had loaded, the machine it was on and the save it can be sent back to - marked as a run
    /// that did not end, with no error, because nothing in that process ever caught one (goal.md).
    /// </summary>
    [Test]
    public void Install_AfterARunThatWasKilled_WritesAReportFromWhatThatRunLeftOnDisk()
    {
        var log = ALogFileOfARunThatWasKilled();
        AMarkerOfARunThatIsGone(log);

        using var guard = AGuard();

        var report = TheOneReport(guard);
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("uncleanExit").GetBoolean(), Is.True);
            Assert.That(report.GetProperty("error").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(report.GetProperty("thread").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(report.GetProperty("tick").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(report.GetProperty("game").GetString(), Is.EqualTo("1.4.0"));
            Assert.That(report.GetProperty("packs")[0].GetProperty("id").GetString(), Is.EqualTo("base"));
            Assert.That(report.GetProperty("mods")[0].GetProperty("id").GetString(), Is.EqualTo("till"));
            Assert.That(report.GetProperty("contentFingerprint").GetString(), Is.EqualTo("3f9c1a"));
            Assert.That(
                report.GetProperty("machine").GetProperty("processor").GetString(), Is.EqualTo("a processor"));
            Assert.That(
                PrivateText.Resolved(report.GetProperty("lastGoodSave").GetString()!),
                Is.EqualTo(TheSave),
                "the way back is named under a root, and a reader on this machine puts it back");
            Assert.That(
                guard.RunsThatDidNotEnd[0].LastGoodSave,
                Is.EqualTo(TheSave),
                "the game is told the way back, not only the report");
        });
    }

    // A process that was killed left nothing in memory, so its own log file is the only log its report can
    // hold: a report without it says nothing about what the run was doing.
    [Test]
    public void Install_AfterARunThatWasKilled_PutsTheEndOfThatRunsLogInTheReport()
    {
        AMarkerOfARunThatIsGone(ALogFileOfARunThatWasKilled());

        using var guard = AGuard();

        var kept = TheOneReport(guard).GetProperty("recentLog");
        var copied = Path.Combine(guard.RunsThatDidNotEnd[0].Report, kept.GetProperty("file").GetString()!);
        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(copied), Is.EqualTo(TheLog));
            Assert.That(kept.GetProperty("bytes").GetInt64(), Is.EqualTo(Encoding.UTF8.GetByteCount(TheLog)));
        });
    }

    // A run that kept no log file at all, or whose log has gone: the report says so rather than leaving a
    // reader to wonder whether the run logged nothing.
    [Test]
    public void Install_AfterARunWhoseLogIsNotThere_SaysSoInTheReportAndWritesItAllTheSame()
    {
        AMarkerOfARunThatIsGone(Path.Combine(_reports, "a-log-that-was-deleted.jsonl"));

        using var guard = AGuard();

        var kept = TheOneReport(guard).GetProperty("recentLog");
        Assert.Multiple(() =>
        {
            Assert.That(kept.GetProperty("file").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(kept.GetProperty("notWritten").GetString(), Is.Not.Empty);
        });
    }

    /// <summary>
    /// Two runs started together each leave a marker, and neither is the other's to report: a start claims
    /// only a marker whose run is gone. This process is one such live run.
    /// </summary>
    [Test]
    public void Install_WhileAnotherRunIsStillGoing_ReportsNothingAndLeavesThatRunsMarkerAlone()
    {
        using var stillGoing = AGuard();
        var itsMarker = RunMarkerFile.In(_reports).Single();

        using var started = AGuard();

        Assert.Multiple(() =>
        {
            Assert.That(started.RunsThatDidNotEnd, Is.Empty);
            Assert.That(started.MarkersIgnored, Is.Empty, "a run that is going is nothing gone wrong");
            Assert.That(File.Exists(itsMarker), "the run it belongs to is still writing it");
            Assert.That(Directory.GetDirectories(_reports), Is.Empty);
        });
    }

    [Test]
    public void Install_AfterARunThatEndedProperly_HasNothingToReport()
    {
        AGuard().Dispose();

        using var started = AGuard();

        Assert.Multiple(() =>
        {
            Assert.That(started.RunsThatDidNotEnd, Is.Empty);
            Assert.That(started.MarkersIgnored, Is.Empty);
            Assert.That(Directory.GetDirectories(_reports), Is.Empty);
        });
    }

    // One crash, one report: a start that has reported a run takes its marker with it, so the start after
    // that finds nothing of it.
    [Test]
    public void Install_TwiceAfterOneRunThatWasKilled_ReportsItOnlyOnce()
    {
        AMarkerOfARunThatIsGone(ALogFileOfARunThatWasKilled());
        using (AGuard())
        {
        }

        using var started = AGuard();

        Assert.Multiple(() =>
        {
            Assert.That(started.RunsThatDidNotEnd, Is.Empty);
            Assert.That(Directory.GetDirectories(_reports), Has.Length.EqualTo(1));
        });
    }

    /// <summary>
    /// A folder a game names may be shared or synchronised between machines, where a process id means
    /// nothing: such a marker is left alone and said to have been, never reported as a crash (goal.md).
    /// </summary>
    [Test]
    public void Install_WhereAMarkerCameFromARunOnAnotherMachine_LeavesItAloneAndSaysSo()
    {
        var another = AMarkerOfARunThatIsGone(logFile: null, machine: "another machine altogether");

        using var guard = AGuard();

        Assert.Multiple(() =>
        {
            Assert.That(guard.RunsThatDidNotEnd, Is.Empty);
            Assert.That(guard.MarkersIgnored, Has.One.Contains("another machine"));
            Assert.That(File.Exists(another), "a marker of another machine is not this start's to remove");
            Assert.That(Directory.GetDirectories(_reports), Is.Empty);
        });
    }

    [Test]
    public void Install_WhereAFileIsNoMarkerThisBuildCanRead_LeavesItAloneAndSaysSo()
    {
        var odd = Path.Combine(_reports, "run-from-somewhere-else.marker");
        File.WriteAllText(odd, "this is not a marker of any shape the engine knows");

        using var guard = AGuard();

        Assert.Multiple(() =>
        {
            Assert.That(guard.RunsThatDidNotEnd, Is.Empty);
            Assert.That(guard.MarkersIgnored, Has.One.Contains("not a marker"));
            Assert.That(File.Exists(odd));
            Assert.That(Directory.GetDirectories(_reports), Is.Empty);
        });
    }

    /// <summary>
    /// A run that crashed wrote its own report before it ended, which says far more than one made from a
    /// marker: the next start offers the player that report and the save that run can be sent back to, and
    /// writes no second report of its own (goal.md, "The way back").
    /// </summary>
    [Test]
    public void Install_AfterARunThatReportedItself_OffersThatReportAndWritesNoOther()
    {
        var itsReport = AReportFolderARunLeftBehind();
        var itsMarker = AMarkerOfARunThatIsGone(logFile: null, report: itsReport);

        using var guard = AGuard();

        Assert.Multiple(() =>
        {
            Assert.That(guard.RunsThatDidNotEnd, Has.Length.EqualTo(1));
            Assert.That(guard.RunsThatDidNotEnd[0].Report, Is.EqualTo(itsReport));
            Assert.That(guard.RunsThatDidNotEnd[0].LastGoodSave, Is.EqualTo(TheSave));
            Assert.That(
                Directory.GetDirectories(_reports),
                Is.EqualTo(new[] { itsReport }),
                "the report that run wrote, and no second one made from its marker");
            Assert.That(File.Exists(itsMarker), Is.False, "the run has been offered; its marker is done with");
        });
    }

    // The owner may empty the folder between two runs, and a report that is not there is nothing to offer:
    // the line says which folder went, so that it can be told from a marker that was never read.
    [Test]
    public void Install_AfterARunWhoseOwnReportHasGone_OffersNothingAndSaysWhichFolderWent()
    {
        AMarkerOfARunThatIsGone(logFile: null, report: "crash-20261224-180407-d0a799");

        using var guard = AGuard();

        Assert.Multiple(() =>
        {
            Assert.That(guard.RunsThatDidNotEnd, Is.Empty);
            Assert.That(guard.MarkersIgnored, Has.One.Contains("crash-20261224-180407-d0a799"));
            Assert.That(Directory.GetDirectories(_reports), Is.Empty);
        });
    }

    private CrashGuard AGuard() => CrashGuard.Install(_reports, TimeProvider.System, () => 0);

    // A folder of the shape a crashed run leaves its report in, which is all a later start needs of it: the
    // start offers the folder and never opens what is inside.
    private string AReportFolderARunLeftBehind()
    {
        var folder = Path.Combine(_reports, "crash-20261224-180407-d0a799");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, CrashReport.FileName), "{}");
        return folder;
    }

    private string TheSave => Path.Combine(_reports, "harvest.esav");

    private string ALogFileOfARunThatWasKilled()
    {
        var log = Path.Combine(_reports, "the-run-that-was-killed.jsonl");
        File.WriteAllText(log, TheLog);
        return log;
    }

    // A marker of a run that is no longer there: a process id higher than any Windows or Linux gives out,
    // which is the one way to have a marker of a dead run without killing a process.
    private string AMarkerOfARunThatIsGone(string? logFile, string? machine = null, string? report = null)
    {
        var marker = RunMarker.OfThisRun(
            new CrashedRun(new CrashFacts
            {
                Game = "1.4.0",
                Mods = [new VersionedId("till", "2.0.0")],
                Packs = [new VersionedId("base", "1.0.0")],
                ContentFingerprint = "3f9c1a",
            })
            {
                Machine = new MachineFacts { System = "a system", Processor = "a processor" },
                LastGoodSave = TheSave,
            },
            logFile) with
        {
            ProcessId = int.MaxValue,
            MachineFingerprint = machine ?? RunMarker.FingerprintOfThisMachine(),
            Report = report,
        };

        var path = Path.Combine(_reports, "run-that-is-gone" + RunMarkerFile.Extension);
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        marker.RenderTo(file);
        return path;
    }

    private static JsonElement TheOneReport(CrashGuard guard)
    {
        Assert.That(guard.RunsThatDidNotEnd, Has.Length.EqualTo(1), "one run that did not end, one report");
        var manifest = Path.Combine(guard.RunsThatDidNotEnd[0].Report, CrashReport.FileName);
        return JsonDocument.Parse(File.ReadAllText(manifest)).RootElement;
    }
}
