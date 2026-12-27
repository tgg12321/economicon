// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// What a run will spend on moment reports and what becomes of a request that does not finish: how many are
/// collected at once, what a press beyond that is told, and that cancelling, a failure and shutdown each
/// release what the request was holding and leave no folder a reader would count as a report (goal.md,
/// "Reports are portable and completion is unambiguous").
/// </summary>
public class MomentRequestsTests
{
    private static readonly RunFacts ARunOfTheTill = new()
    {
        Game = "the till 1.4.0",
        Packs = [new VersionedId("sample", "1.0.0")],
    };

    private static readonly TimeSpan LongEnough = TimeSpan.FromSeconds(5);

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-moment-requests-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    /// <summary>
    /// A press beyond what the run collects at once is told so, with the bound itself in the reason, and the
    /// requests already collecting keep every piece of their own evidence.
    /// </summary>
    [Test]
    public void TryBegin_BeyondTheRequestsARunCollectsAtOnce_IsRefusedNamingTheBound()
    {
        using var requests = ARun(new MomentReportLimits { Outstanding = 2 });
        requests.TryBegin(ARunOfTheTill, new MachineFacts(), out var first, out _);
        requests.TryBegin(ARunOfTheTill, new MachineFacts(), out var second, out _);

        var another = requests.TryBegin(ARunOfTheTill, new MachineFacts(), out var refusedRequest, out var why);

        Assert.Multiple(() =>
        {
            Assert.That(another, Is.False);
            Assert.That(refusedRequest, Is.Null);
            Assert.That(why, Does.Contain("2"), "the reason names the bound it went past");
            Assert.That(requests.HowManyAreCollecting, Is.EqualTo(2));
            Assert.That(first!.Report.Folder, Is.Not.EqualTo(second!.Report.Folder));
        });
    }

    /// <summary>
    /// A refused press writes nothing at all: no folder is made for it, so it cannot overwrite the evidence
    /// of the request that is already collecting, and the frame pays no disk for being told no.
    /// </summary>
    [Test]
    public void TryBegin_Refused_MakesNoFolderOfItsOwn()
    {
        using var requests = ARun(new MomentReportLimits { Outstanding = 1 });
        requests.TryBegin(ARunOfTheTill, new MachineFacts(), out _, out _);
        var foldersAfterTheFirst = Directory.GetDirectories(_reports).Length;

        requests.TryBegin(ARunOfTheTill, new MachineFacts(), out _, out _);

        Assert.That(Directory.GetDirectories(_reports), Has.Length.EqualTo(foldersAfterTheFirst));
    }

    /// <summary>
    /// A reports folder that cannot be made into is a refusal with the system's own reason, not an error out
    /// of the press: the frame is told there is no report and goes on drawing.
    /// </summary>
    [Test]
    public void TryBegin_WhereNoFolderCanBeMade_IsRefusedWithTheSystemsReason()
    {
        var aFileWhereTheFolderShouldBe = Path.Combine(_reports, "reports");
        File.WriteAllText(aFileWhereTheFolderShouldBe, "not a folder");
        using var requests = new MomentRequests(
            aFileWhereTheFolderShouldBe, AClock(), new MomentReportLimits(), recentLog: null);

        var began = requests.TryBegin(ARunOfTheTill, new MachineFacts(), out var request, out var why);

        Assert.Multiple(() =>
        {
            Assert.That(began, Is.False);
            Assert.That(request, Is.Null);
            Assert.That(why, Does.Contain("folder"));
        });
    }

    /// <summary>
    /// Cancelling while the request is still waiting for its evidence ends it at once - the thread waiting
    /// for a picture that is not coming is let go - publishes no report, and leaves no folder behind.
    /// </summary>
    [Test]
    public void Cancel_WhileTheEvidenceIsStillWaitedFor_LeavesNoFolderAndPublishesNothing()
    {
        using var requests = ARun(new MomentReportLimits { EvidenceWait = TimeSpan.FromMinutes(5) });
        requests.TryBegin(ARunOfTheTill, new MachineFacts(), out var request, out _);
        var folder = request!.Report.Folder;

        requests.Cancel(request);
        var ended = WhatEnded(requests);

        Assert.Multiple(() =>
        {
            Assert.That(ended.How, Is.EqualTo(HowAMomentEnded.Cancelled));
            Assert.That(ended.Why, Is.Null);
            Assert.That(Directory.Exists(folder), Is.False, "nothing of it is left for a reader to find");
            Assert.That(requests.HowManyAreCollecting, Is.Zero);
        });
    }

    /// <summary>
    /// Cancelling after the evidence is collected removes the picture and the save that were written for it
    /// as well: a report nobody submitted is a report nobody keeps.
    /// </summary>
    [Test]
    public void Cancel_AfterTheEvidenceIsCollected_RemovesTheEvidenceWithTheFolder()
    {
        using var requests = ARun(new MomentReportLimits());
        requests.TryBegin(ARunOfTheTill, new MachineFacts(), out var request, out _);
        var folder = request!.Report.Folder;
        AllTheEvidenceOf(request);
        Assert.That(SpinWait.SpinUntil(() => File.Exists(request.Report.Save), 5_000), Is.True);

        requests.Cancel(request);
        var ended = WhatEnded(requests);

        Assert.Multiple(() =>
        {
            Assert.That(ended.How, Is.EqualTo(HowAMomentEnded.Cancelled));
            Assert.That(Directory.Exists(folder), Is.False);
        });
    }

    /// <summary>
    /// The copy of the world a cancelled request was holding goes with it. A copy is a whole world's stores,
    /// so one left behind by every cancelled press is the memory of the run (goal.md, <i>Risks</i>).
    /// </summary>
    [Test]
    public void Cancel_WhileHoldingTheCopyOfTheWorld_ReleasesIt()
    {
        using var requests = ARun(new MomentReportLimits { EvidenceWait = TimeSpan.FromMinutes(5) });
        requests.TryBegin(ARunOfTheTill, new MachineFacts(), out var request, out _);
        var world = new byte[1 << 20];
        request!.StateCopied(new StateOfTheMoment(9, to => to.Write(world), NotCopied: null));
        var heldWhileCollecting = request.HoldsTheCopyOfTheWorld;

        requests.Cancel(request);
        WhatEnded(requests);

        Assert.Multiple(() =>
        {
            Assert.That(heldWhileCollecting, Is.True, "the copy is held until its save is written");
            Assert.That(
                request.HoldsTheCopyOfTheWorld,
                Is.False,
                "the cancelled request still holds the world it copied");
        });
    }

    /// <summary>
    /// Evidence that never arrives ends the request as failed, naming the stage it was waiting at, rather
    /// than holding the report's thread for a capture or a simulation that has stopped answering.
    /// </summary>
    [Test]
    public void TryBegin_WhoseEvidenceNeverArrives_EndsFailedNamingTheStageItWaitedAt()
    {
        using var requests = ARun(new MomentReportLimits { EvidenceWait = TimeSpan.FromMilliseconds(20) });
        requests.TryBegin(ARunOfTheTill, new MachineFacts(), out var request, out _);
        var folder = request!.Report.Folder;

        var ended = WhatEnded(requests);

        Assert.Multiple(() =>
        {
            Assert.That(ended.How, Is.EqualTo(HowAMomentEnded.Failed));
            Assert.That(ended.Stage, Is.EqualTo("the evidence"));
            Assert.That(ended.Why, Is.Not.Null.And.Not.Empty);
            Assert.That(Directory.Exists(folder), Is.False, "and no folder a listing could count");
        });
    }

    /// <summary>
    /// A disk that refuses every write ends the request as failed at the manifest, with the system's own
    /// reason, and leaves no folder a reader would read as a finished report.
    /// </summary>
    [Test]
    public void Submit_OnADiskWithNoRoom_EndsFailedNamingTheManifestAndItsReason()
    {
        using var requests = new MomentRequests(
            _reports, AClock(), new MomentReportLimits(), recentLog: null, ADiskWithNoRoom);
        requests.TryBegin(ARunOfTheTill, new MachineFacts(), out var request, out _);
        var folder = request!.Report.Folder;
        AllTheEvidenceOf(request);

        requests.Submit(request, "the till jammed");
        var ended = WhatEnded(requests);

        Assert.Multiple(() =>
        {
            Assert.That(ended.How, Is.EqualTo(HowAMomentEnded.Failed));
            Assert.That(ended.Stage, Is.EqualTo("the manifest"));
            Assert.That(ended.Why, Is.EqualTo(AFullDisk.NoSpaceLeft));
            Assert.That(Directory.Exists(folder), Is.False);
        });
    }

    /// <summary>
    /// A capture that failed costs the picture and not the report: the moment is still worth its save, its
    /// log and the note, and the manifest says why there is no picture. Whatever the failed capture left of
    /// the file goes, so the manifest never names bytes a reader would find no picture in.
    /// </summary>
    [Test]
    public void Submit_AfterTheCaptureFailed_PublishesTheRestAndLeavesNoPictureFile()
    {
        using var requests = ARun(new MomentReportLimits());
        requests.TryBegin(ARunOfTheTill, new MachineFacts(), out var request, out _);
        request!.PictureSelected(new PictureOfTheMoment(91, ShownTick: 7, Views: [], NotWritten: null));
        File.WriteAllText(request.Report.Picture, "half a picture");
        request.PictureWritten("the download never finished");
        request.StateCopied(new StateOfTheMoment(9, to => to.Write("the world"u8), NotCopied: null));

        requests.Submit(request, "the till jammed");
        var ended = WhatEnded(requests);

        Assert.Multiple(() =>
        {
            Assert.That(ended.How, Is.EqualTo(HowAMomentEnded.Published));
            Assert.That(
                File.Exists(Path.Combine(ended.Folder, MomentReport.FileName)),
                Is.True,
                "the moment is still worth the rest of its evidence");
            Assert.That(File.Exists(Path.Combine(ended.Folder, MomentReport.PictureFileName)), Is.False);
        });
    }

    /// <summary>
    /// Shutting down while a request is in flight lets go of every stage it was waiting at, removes its
    /// folder and ends the thread the reports were collected on, so nothing of the run outlives it.
    /// </summary>
    [Test]
    public void Dispose_WhileARequestIsInFlight_EndsItAndLeavesNoHalfWrittenReport()
    {
        var requests = ARun(new MomentReportLimits { EvidenceWait = TimeSpan.FromMinutes(5) });
        requests.TryBegin(ARunOfTheTill, new MachineFacts(), out var request, out _);
        var folder = request!.Report.Folder;

        requests.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(Directory.Exists(folder), Is.False);
            Assert.That(requests.HowManyAreCollecting, Is.Zero);
            Assert.That(Directory.GetDirectories(_reports), Is.Empty, "no folder was left half written");
        });
    }

    /// <summary>
    /// A run goes on reporting after a request was given up: the next press takes the slot the cancelled one
    /// held and writes a whole bundle (goal.md, "Resources are released and a later request can succeed").
    /// </summary>
    [Test]
    public void TryBegin_AfterOneWasCancelled_WritesAWholeBundle()
    {
        using var requests = ARun(new MomentReportLimits());
        requests.TryBegin(ARunOfTheTill, new MachineFacts(), out var cancelled, out _);
        requests.Cancel(cancelled!);
        WhatEnded(requests);

        var began = requests.TryBegin(ARunOfTheTill, new MachineFacts(), out var request, out var why);
        AllTheEvidenceOf(request!);
        requests.Submit(request!, "the till jammed again");
        var ended = WhatEnded(requests);

        Assert.Multiple(() =>
        {
            Assert.That(began, Is.True, why);
            Assert.That(ended.How, Is.EqualTo(HowAMomentEnded.Published));
            Assert.That(File.Exists(Path.Combine(ended.Folder, MomentReport.FileName)), Is.True);
            Assert.That(File.Exists(Path.Combine(ended.Folder, MomentReport.PictureFileName)), Is.True);
            Assert.That(File.Exists(Path.Combine(ended.Folder, MomentReport.SaveFileName)), Is.True);
        });
    }

    /// <summary>A run that collects no requests at all is a configuration no press could ever use.</summary>
    [Test]
    public void Outstanding_SetToNone_IsRefusedWhereItIsSet() =>
        Assert.That(
            () => new MomentReportLimits { Outstanding = 0 },
            Throws.InstanceOf<ArgumentOutOfRangeException>());

    /// <summary>
    /// The ring the run's log is kept in is the one the limits describe, so the bytes a report may hold of
    /// the log are set in one place and read by both the log and the report.
    /// </summary>
    [Test]
    public void NewRecentLog_IsTheRingTheLimitsDescribe()
    {
        var ring = new MomentReportLimits { RecentLogBytes = 4_096, RecentLogLines = 2 }.NewRecentLog();
        using var log = new JsonLinesLog(
            Stream.Null, world: 1, Microsoft.Extensions.Logging.LogLevel.Information, 1_000, ring);
        var logger = log.CreateLogger("tilly.tills");
        logger.Write(Microsoft.Extensions.Logging.LogLevel.Warning, "one");
        logger.Write(Microsoft.Extensions.Logging.LogLevel.Warning, "two");
        logger.Write(Microsoft.Extensions.Logging.LogLevel.Warning, "three");

        using var copied = new MemoryStream();
        var kept = ring.TryCopyTo(copied, LongEnough);

        Assert.That(kept!.Value.LinesNotKept, Is.EqualTo(1), "the oldest line fell off a ring of two");
    }

    private static StandingClock AClock() =>
        new(new DateTimeOffset(2026, 12, 25, 10, 15, 30, TimeSpan.Zero));

    private static AFullDisk ADiskWithNoRoom(string path) => new(File.Create(path));

    /// <summary>Every stage of one request told, as the three threads of a real run tell them.</summary>
    private static void AllTheEvidenceOf(MomentBeingCollected request)
    {
        request.PictureSelected(new PictureOfTheMoment(91, ShownTick: 7, Views: [], NotWritten: null));
        File.WriteAllText(request.Report.Picture, "a picture of the moment");
        request.PictureWritten(notWritten: null);
        request.StateCopied(
            new StateOfTheMoment(9, to => to.Write(Encoding.UTF8.GetBytes("the world at tick 9")), null));
    }

    private static MomentThatEnded WhatEnded(MomentRequests requests)
    {
        MomentThatEnded? ended = null;
        Assert.That(
            SpinWait.SpinUntil(() => requests.TryTakeWhatEnded(out ended), 10_000),
            Is.True,
            "the request never ended");
        return ended!;
    }

    private MomentRequests ARun(MomentReportLimits limits) =>
        new(_reports, AClock(), limits, limits.NewRecentLog());

    /// <summary>
    /// The folder the reports go in is made before any report is asked for, and the way it is made is walked
    /// once there: the press that asks for the first report of a run would otherwise make that folder in the
    /// frame the player is watching, which is milliseconds of disk on the frame thread
    /// (work/moment-report-frame/goal.md, <c>Done when</c>). Asked a second time it makes nothing, so a
    /// caller preparing a piece a frame knows when there is nothing left.
    /// </summary>
    [Test]
    public void PrepareTheWayAReportBegins_BeforeAnyReportIsAskedFor_MakesTheFolderTheyGoInOnce()
    {
        var folderNoRunHasMadeYet = Path.Combine(_reports, "reports");
        using var requests = new MomentRequests(
            folderNoRunHasMadeYet, AClock(), new MomentReportLimits(), recentLog: null);

        var made = requests.PrepareTheWayAReportBegins();
        var again = requests.PrepareTheWayAReportBegins();

        Assert.Multiple(() =>
        {
            Assert.That(made, Is.True, "the first call made the one piece there is");
            Assert.That(again, Is.False, "and the second had nothing left to make");
            Assert.That(requests.PiecesOfTheWayAReportBeginsMade, Is.EqualTo(1), "pieces made");
            Assert.That(Directory.Exists(folderNoRunHasMadeYet), Is.True, "the folder the reports go in");
            Assert.That(
                Directory.GetFileSystemEntries(folderNoRunHasMadeYet),
                Is.Empty,
                "and nothing left in it: the folder the way was walked on went with the walk");
        });
    }

    /// <summary>
    /// A press that came before the preparation did made that piece itself, so nothing is left to prepare
    /// after it: a caller going on preparing would be making what is already there.
    /// </summary>
    [Test]
    public void PrepareTheWayAReportBegins_AfterAReportWasBegun_HasNothingLeftToMake()
    {
        using var requests = ARun(new MomentReportLimits());
        requests.TryBegin(ARunOfTheTill, new MachineFacts(), out var request, out _);

        Assert.Multiple(() =>
        {
            Assert.That(requests.PrepareTheWayAReportBegins(), Is.False, "nothing left to make");
            Assert.That(requests.PiecesOfTheWayAReportBeginsMade, Is.EqualTo(1), "the press made it");
        });

        requests.Cancel(request!);
    }
}
