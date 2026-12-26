// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// Collecting one moment's evidence across the three threads it comes from: the frame selects the picture,
/// the capture writes it on a thread of its own, the simulation copies the state at a boundary of its own,
/// and the report's own thread writes the save, the log and the manifest. No stage waits on another's thread
/// and no stage's evidence can reach another request (goal.md, "Capture stays off the frame's critical path").
/// </summary>
public class MomentBeingCollectedTests
{
    private static readonly RunFacts ARunOfTheTill = new()
    {
        Game = "the till 1.4.0",
        Packs = [new VersionedId("sample", "1.0.0")],
    };

    private static readonly TimeSpan LongEnough = TimeSpan.FromSeconds(5);

    private readonly List<MomentBeingCollected> _collecting = [];

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-moment-collected-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder()
    {
        foreach (var collecting in _collecting)
        {
            collecting.Dispose();
        }

        _collecting.Clear();
        Directory.Delete(_reports, recursive: true);
    }

    /// <summary>
    /// The whole of one request: the frame picks the picture, the capture finishes it, the simulation hands
    /// over its copy, and the report's thread writes the save, the log and last of all the manifest that
    /// says the report is finished.
    /// </summary>
    [Test]
    public void Published_AfterEveryStageTold_WritesABundleNamingEveryPieceOfEvidence()
    {
        var collecting = ACollection(out var report);
        collecting.PictureSelected(APictureOfFrame(91, shownTick: 7));
        File.WriteAllText(report.Picture, "a picture of the moment");
        collecting.PictureWritten(notWritten: null);
        collecting.StateCopied(AStateAt(9, "the world at tick 9"));

        var ready = collecting.CollectTheEvidence(LongEnough);
        collecting.Published("the till jammed");

        var manifest = TheManifestIn(report);
        Assert.Multiple(() =>
        {
            Assert.That(ready, Is.True);
            Assert.That(manifest.GetProperty("note").GetString(), Is.EqualTo("the till jammed"));
            Assert.That(manifest.GetProperty("picture").GetProperty("frame").GetInt64(), Is.EqualTo(91));
            Assert.That(manifest.GetProperty("save").GetProperty("tick").GetInt64(), Is.EqualTo(9));
            Assert.That(
                manifest.GetProperty("save").GetProperty("ticksAfterThePicture").GetInt64(), Is.EqualTo(2));
            Assert.That(manifest.GetProperty("recentLog").GetProperty("lastLine").GetInt64(), Is.EqualTo(1));
            Assert.That(File.ReadAllText(report.Save), Is.EqualTo("the world at tick 9"));
        });
    }

    /// <summary>
    /// The threads that tell the collection what happened never wait for one another: the frame's own call
    /// and the capture's own call return whether or not the simulation has copied anything yet. Only the
    /// report's own thread waits, inside <c>CollectTheEvidence</c>.
    /// </summary>
    [Test]
    public void PictureWritten_WhileTheStateHasNotBeenCopied_ReturnsWithoutWaitingForIt()
    {
        var collecting = ACollection(out var report);

        collecting.PictureSelected(APictureOfFrame(91, shownTick: 7));
        File.WriteAllText(report.Picture, "a picture of the moment");
        collecting.PictureWritten(notWritten: null);

        Assert.Multiple(() =>
        {
            Assert.That(
                collecting.CollectTheEvidence(TimeSpan.Zero),
                Is.False,
                "the state has not been copied, so the evidence is not ready");
            Assert.That(
                File.Exists(report.Save),
                Is.False,
                "and nothing of the save was written from a copy that never came");
        });
    }

    /// <summary>
    /// The frame starts the capture to learn which frame it got, so the capture may finish before the frame
    /// has told what it selected. The picture's stage waits for both tellings, whichever lands second, or a
    /// report would name no frame at all for a picture that is sitting beside its manifest.
    /// </summary>
    [Test]
    public void PictureWritten_BeforeTheFrameToldWhatItSelected_StillKeepsTheFrameItWasTakenOf()
    {
        var collecting = ACollection(out var report);
        File.WriteAllText(report.Picture, "a picture of the moment");

        collecting.PictureWritten(notWritten: null);
        collecting.StateCopied(AStateAt(9, "the world at tick 9"));
        var readyBeforeTheFrameTold = collecting.CollectTheEvidence(TimeSpan.Zero);
        collecting.PictureSelected(APictureOfFrame(91, shownTick: 7));
        var ready = collecting.CollectTheEvidence(LongEnough);
        collecting.Published("the till jammed");

        var picture = TheManifestIn(report).GetProperty("picture");
        Assert.Multiple(() =>
        {
            Assert.That(readyBeforeTheFrameTold, Is.False, "one telling of two is not a picture");
            Assert.That(ready, Is.True);
            Assert.That(picture.GetProperty("frame").GetInt64(), Is.EqualTo(91));
            Assert.That(picture.GetProperty("file").GetString(), Is.EqualTo("picture.png"));
        });
    }

    /// <summary>
    /// A request whose evidence never arrives is given up within the time it was allowed, rather than
    /// holding the report's thread for a capture or a simulation that will never answer.
    /// </summary>
    [Test]
    public void CollectTheEvidence_WithAPictureThatIsNeverFinished_GivesUpWithinItsWait()
    {
        var collecting = ACollection(out _);
        collecting.PictureSelected(APictureOfFrame(91, shownTick: 7));
        collecting.StateCopied(AStateAt(9, "the world at tick 9"));

        Assert.That(collecting.CollectTheEvidence(TimeSpan.FromMilliseconds(50)), Is.False);
    }

    /// <summary>
    /// A frame that found no capture free selected a frame all the same and there is nothing more to wait
    /// for: the request goes on to its remaining evidence rather than waiting for a picture nobody is taking.
    /// </summary>
    [Test]
    public void PictureSelected_ThatNoCaptureWasFreeFor_NeedsNoPictureWrittenAndSaysSoInTheManifest()
    {
        var collecting = ACollection(out var report);
        collecting.PictureSelected(
            new PictureOfTheMoment(Frame: 91, ShownTick: 7, Views: [], "a picture was already being written"));
        collecting.StateCopied(AStateAt(9, "the world at tick 9"));

        var ready = collecting.CollectTheEvidence(LongEnough);
        collecting.Published("the till jammed");

        var picture = TheManifestIn(report).GetProperty("picture");
        Assert.Multiple(() =>
        {
            Assert.That(ready, Is.True);
            Assert.That(picture.GetProperty("file").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(
                picture.GetProperty("notWritten").GetString(), Is.EqualTo("a picture was already being written"));
            Assert.That(picture.GetProperty("frame").GetInt64(), Is.EqualTo(91));
        });
    }

    /// <summary>
    /// The manifest says what every piece of evidence came to, so it cannot be written before they are:
    /// publishing early would leave a finished report naming files that are not there.
    /// </summary>
    [Test]
    public void Published_BeforeTheEvidenceIsCollected_IsRefusedAndLeavesNoFinishedReport()
    {
        var collecting = ACollection(out var report);
        collecting.PictureSelected(APictureOfFrame(91, shownTick: 7));

        Assert.Multiple(() =>
        {
            Assert.That(() => collecting.Published("the till jammed"), Throws.InvalidOperationException);
            Assert.That(File.Exists(Path.Combine(report.Folder, MomentReport.FileName)), Is.False);
        });
    }

    /// <summary>
    /// The copy the simulation handed over is what the save is made of, and the world goes on ticking the
    /// moment the boundary passes. The save holds the state as it was copied and not as the world stands
    /// when the report's thread gets to it (goal.md, "Retain stable copied data until background consumers
    /// finish").
    /// </summary>
    [Test]
    public void CollectTheEvidence_WritesTheStateAsItWasCopied_AndNotAsTheWorldStandsWhenItIsWritten()
    {
        var collecting = ACollection(out var report);
        var theWorld = new StringBuilder("takings 400");
        collecting.PictureSelected(APictureOfFrame(91, shownTick: 7));
        File.WriteAllText(report.Picture, "a picture of the moment");
        collecting.PictureWritten(notWritten: null);
        collecting.StateCopied(ACopyOf(theWorld, atTick: 9));

        theWorld.Clear().Append("takings 900");
        collecting.CollectTheEvidence(LongEnough);

        Assert.That(
            File.ReadAllText(report.Save), Is.EqualTo("takings 400"), "the world went on to takings 900");
    }

    /// <summary>
    /// Two requests, told out of order, each keep their own evidence: a picture, a state and a log belong to
    /// the request they were taken for, whatever order the threads telling them happen to run in.
    /// </summary>
    [Test]
    public void TwoRequestsToldOutOfOrder_KeepEachPieceOfEvidenceWithTheRequestItWasTakenFor()
    {
        var first = ACollection(out var firstReport);
        var second = ACollection(out var secondReport);

        first.PictureSelected(APictureOfFrame(91, shownTick: 7));
        second.PictureSelected(APictureOfFrame(140, shownTick: 11));
        File.WriteAllText(secondReport.Picture, "the second picture");
        second.PictureWritten(notWritten: null);
        second.StateCopied(AStateAt(13, "the world at tick 13"));
        File.WriteAllText(firstReport.Picture, "the first picture");
        first.PictureWritten(notWritten: null);
        first.StateCopied(AStateAt(9, "the world at tick 9"));
        second.CollectTheEvidence(LongEnough);
        first.CollectTheEvidence(LongEnough);
        second.Published("the second moment");
        first.Published("the first moment");

        var one = TheManifestIn(firstReport);
        var two = TheManifestIn(secondReport);
        Assert.Multiple(() =>
        {
            Assert.That(one.GetProperty("note").GetString(), Is.EqualTo("the first moment"));
            Assert.That(one.GetProperty("picture").GetProperty("frame").GetInt64(), Is.EqualTo(91));
            Assert.That(one.GetProperty("save").GetProperty("tick").GetInt64(), Is.EqualTo(9));
            Assert.That(File.ReadAllText(firstReport.Save), Is.EqualTo("the world at tick 9"));
            Assert.That(two.GetProperty("note").GetString(), Is.EqualTo("the second moment"));
            Assert.That(two.GetProperty("picture").GetProperty("frame").GetInt64(), Is.EqualTo(140));
            Assert.That(two.GetProperty("save").GetProperty("tick").GetInt64(), Is.EqualTo(13));
            Assert.That(File.ReadAllText(secondReport.Save), Is.EqualTo("the world at tick 13"));
        });
    }

    /// <summary>
    /// A copy handed over after the state's stage has been answered is dropped where it arrives: it was
    /// taken for an earlier request, and the reason the stage was answered with stands (adversary round 1,
    /// F2).
    /// </summary>
    [Test]
    public void StateCopied_AfterTheStageWasAnswered_WritesNoSaveAndKeepsTheReasonItWasAnsweredWith()
    {
        const string TheLastCopyHadNotComeBack = "the copy the report before this one asked for had not come back";
        var collecting = ACollection(out var report);
        collecting.PictureSelected(APictureOfFrame(91, shownTick: 7));
        File.WriteAllText(report.Picture, "a picture of the moment");
        collecting.PictureWritten(notWritten: null);
        collecting.StateCopied(new StateOfTheMoment(9, Write: null, TheLastCopyHadNotComeBack));

        collecting.StateCopied(AStateAt(9, "the world of the moment before this one"));
        var ready = collecting.CollectTheEvidence(LongEnough);
        collecting.Published("the till jammed");

        var save = TheManifestIn(report).GetProperty("save");
        Assert.Multiple(() =>
        {
            Assert.That(ready, Is.True, "the stage was answered, so the evidence is ready");
            Assert.That(save.GetProperty("file").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(save.GetProperty("notWritten").GetString(), Is.EqualTo(TheLastCopyHadNotComeBack));
            Assert.That(File.Exists(report.Save), Is.False, "the second copy wrote nothing");
        });
    }

    /// <summary>
    /// The save is never an older state than the picture beside it: a reader is told how far the save stands
    /// past what the picture drew, and that distance running backwards would say the picture shows a state
    /// the save had not reached (docs/formats/moment-report-file.md). A copy that old was taken for an
    /// earlier moment, so no save is written and the manifest says why.
    /// </summary>
    [Test]
    public void CollectTheEvidence_WithACopyTakenBeforeThePictureWasDrawn_WritesNoSaveAndNamesNoDistance()
    {
        var collecting = ACollection(out var report);
        collecting.PictureSelected(APictureOfFrame(91, shownTick: 11));
        File.WriteAllText(report.Picture, "a picture of the moment");
        collecting.PictureWritten(notWritten: null);
        collecting.StateCopied(AStateAt(9, "the world at tick 9"));

        var ready = collecting.CollectTheEvidence(LongEnough);
        collecting.Published("the till jammed");

        var save = TheManifestIn(report).GetProperty("save");
        Assert.Multiple(() =>
        {
            Assert.That(ready, Is.True);
            Assert.That(save.GetProperty("file").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(save.GetProperty("notWritten").GetString(), Is.Not.Null.And.Not.Empty);
            Assert.That(
                save.GetProperty("ticksAfterThePicture").ValueKind,
                Is.EqualTo(JsonValueKind.Null),
                "no save stands beside this manifest to measure against the picture");
            Assert.That(File.Exists(report.Save), Is.False);
        });
    }

    private static PictureOfTheMoment APictureOfFrame(long frame, long shownTick) =>
        new(frame, shownTick, [new ViewInThePicture(new NamespacedId("sample:world"), shownTick)], null);

    /// <summary>
    /// A copy as the simulation takes one at its own boundary: what the world holds now, taken now, written
    /// later. A copy that read the world when the save was written would read whatever it had ticked on to.
    /// </summary>
    private static StateOfTheMoment ACopyOf(StringBuilder world, long atTick)
    {
        var copy = world.ToString();
        return new StateOfTheMoment(atTick, to => to.Write(Encoding.UTF8.GetBytes(copy)), NotCopied: null);
    }

    private static StateOfTheMoment AStateAt(long tick, string what) =>
        new(tick, to => to.Write(Encoding.UTF8.GetBytes(what)), NotCopied: null);

    private static JsonElement TheManifestIn(MomentReport report) =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(report.Folder, MomentReport.FileName))).RootElement;

    /// <summary>A collection of one moment, over a ring the run has logged one line into.</summary>
    private MomentBeingCollected ACollection(out MomentReport report)
    {
        report = MomentReport.Begun(
            _reports, new StandingClock(new DateTimeOffset(2026, 12, 25, 10, 15, 30, TimeSpan.Zero)));
        var ring = new RecentLines(byteCapacity: 4096, lineCapacity: 16);
        using (var log = new JsonLinesLog(
            Stream.Null, world: 1, Microsoft.Extensions.Logging.LogLevel.Information, 1_000, ring))
        {
            log.CreateLogger("tilly.tills")
                .Write(Microsoft.Extensions.Logging.LogLevel.Warning, "the till jammed");
        }

        var collecting = new MomentBeingCollected(report, ARunOfTheTill, new MachineFacts(), ring);
        _collecting.Add(collecting);
        return collecting;
    }
}
