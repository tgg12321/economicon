// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The <c>moment-report</c> scene at a size the fast tier can run: the same sample out of the same packs with
/// the report pack in the same load order, the same key pressed, the same note typed and submit clicked, and
/// the same two reports - the plain one and the one whose background completion is held - collected through
/// the same code the measured row runs, drawn into a hidden window over a grid small enough that a save of it
/// is written in milliseconds.
/// </summary>
/// <remarks>
/// One pass for the whole fixture: a pass owns SDL's process-wide state for its life and only one <c>App</c>
/// may exist in a process at a time (<c>PresentationSuite.ReleaseTheLatestPass</c>). The window is the size
/// the budget names, because the note box is laid out over a game's window and a narrower one would lay it
/// out differently from the measured row; what keeps the fixture in the fast tier is the frames, not the
/// pixels.
/// </remarks>
[TestFixture]
[NonParallelizable]
public sealed class MomentReportLoadTests
{
    // Few warm-up frames, because the owner games on this PC while agents work and every frame here waits for
    // the GPU; the 512 of the measured row are the benchmark's.
    private const int WarmUpFrames = 2;

    // A grid of 4,096 cells rather than the row's million: the scene saves and copies it the same way at any
    // size, and a save of this one is written in milliseconds (AutosaveLoadModule).
    private const int GridSide = 64;

    // The frames the hold waits for here. Four is evidence that the frames went on without waiting, and few
    // enough that the hold is milliseconds even where the machine draws in software.
    private const int FramesTheHoldWaitsFor = 4;

    // Far longer than the flow takes and only ever reached by a stage that never answers: a passing pass is a
    // capture, a copy, two small saves and a few dozen frames.
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(60);

    // The stages a report passes through, in the order a report is collected in: written out here so a scene
    // that renamed or reordered one is a change this test shows rather than one it follows.
    private static readonly string[] TheStagesInOrder =
    [
        "the press", "the request", "the picture", "the evidence", "the note", "the submit", "the bundle",
    ];

    // The frames of the warmed idle report path the pass runs before its press, where the row runs a
    // thousand: enough that the byte count is a number about something, few enough for the fast tier.
    private const int FramesBeforeTheFirstPress = 8;

    // The folder the reports go in, the capture's thread, a download buffer for each of its two slots and one
    // picture taken and let go, the box built, bound, restyled, laid out and its pointer and focus paths
    // walked, and the window told text is being typed: the pieces a press used to make in the one frame it
    // was read in (Economicon.Moments.NoteBox.PrepareOnePiece,
    // Economicon.Moments.MomentReporting.TheWarmUpPicturesOwnSlot).
    private const int PiecesBeforeAPress = 12;

    // The parts of a press the scene reports, named as the report surface opens its zones for them
    // (Economicon.Moments.ReportZones): written out here, so a part the scene stopped reporting, or a zone the
    // press path renamed, is a change this test shows rather than one it follows.
    // The parts of a press that do not overlap: "capture" is left out because it is opened inside the picture
    // zone (MomentReporting.WhatThePressItselfDoes, MomentReporting.Evidence), so a sum including both counts
    // the capture twice and can exceed the frame it was taken in.
    private static readonly string[] ThePartsOfAPressThatDoNotOverlap = ["picture", "box", "layout", "copy"];

    private MomentReportLoad _load = null!;

    [OneTimeSetUp]
    public void RunThePass()
    {
        _load = MomentReportLoad.AtShape(new MomentReportShape
        {
            Width = MomentReportLoad.SceneWidth,
            Height = MomentReportLoad.SceneHeight,
            GridWidth = GridSide,
            GridHeight = GridSide,
            ReportsFolder = MomentReportLoad.TheReportsFolder("moment-report-test"),
            WarmUpFrames = WarmUpFrames,
            FramesBeforeTheFirstPress = FramesBeforeTheFirstPress,
            FramesTheHoldWaitsFor = FramesTheHoldWaitsFor,
        });
        try
        {
            _load.StartTheSession(TimeProvider.System);
            var waited = Stopwatch.StartNew();
            while (waited.Elapsed < GiveUpAfter && _load.TheFlowIsStillRunning)
            {
                _load.BeforeTick();
                _load.RunFrame();
            }
        }
        catch
        {
            _load.Dispose();
            throw;
        }
    }

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load?.Dispose();

    /// <summary>
    /// The whole flow, twice: a press that opened a box, a picture, a copy of the world, a save and a log
    /// written in the background, a note typed into the box, a submit clicked and a bundle closed. A scene
    /// that pressed a key no pack bound, typed into a box the host had not given the keyboard, or clicked
    /// where the submit control was not would publish no report here.
    /// </summary>
    [Test]
    public void Pass_OfTheReportFlow_PublishesEveryReportItAsksFor() =>
        Assert.Multiple(() =>
        {
            Assert.That(_load.ReportsPublished, Is.EqualTo(MomentReportLoad.Reports), "reports published");
            Assert.That(_load.Faults(), Is.Empty, "faults");
        });

    /// <summary>
    /// Each report's stages happened in the order a report is collected in, and the note was typed after the
    /// evidence was ready and before the submit. A scene that typed before the evidence, or that measured the
    /// bundle from the press rather than from the submit, would show another order here.
    /// </summary>
    [TestCase(0)]
    [TestCase(MomentReportLoad.TheHeldReport)]
    public void Stages_OfEachReport_RanInTheOrderAReportIsCollectedIn(int report)
    {
        var stages = _load.Stages.Where(stage => stage.Report == report).Select(stage => stage.What).ToArray();

        Assert.That(stages, Is.EqualTo(TheStagesInOrder));
    }

    /// <summary>
    /// The two latencies are times of their own with the typing between them in neither: the press to the
    /// evidence, and the submit to the bundle, which together are less than the whole press-to-bundle span the
    /// stages recorded. A scene that timed either from the press, or that folded the typing into one of them,
    /// would make the two sum past that span.
    /// </summary>
    [Test]
    public void TheTwoLatencies_OfTheFirstReport_AreTimedApartWithTheTypingInNeither()
    {
        var whole = _load.Stages
            .Single(stage => stage.Report == 0 && string.Equals(stage.What, "the bundle", StringComparison.Ordinal))
            .After;

        Assert.Multiple(() =>
        {
            Assert.That(_load.RequestToEvidenceReady, Is.GreaterThan(TimeSpan.Zero), "the evidence");
            Assert.That(_load.SubmitToComplete, Is.GreaterThan(TimeSpan.Zero), "the bundle");
            Assert.That(
                _load.RequestToEvidenceReady + _load.SubmitToComplete,
                Is.LessThan(whole),
                "the two latencies against the whole flow");
        });
    }

    /// <summary>
    /// The frames went on while the second report's background completion was held, and each of them took a
    /// time of its own: this is the promise that nothing on the frame path waits for a report being written,
    /// measured rather than asserted. A frame thread that waited on the report thread would draw none of them
    /// and the hold would be given up instead.
    /// </summary>
    [Test]
    public void Pass_WhileTheReportsCompletionWasHeld_WentOnDrawingTimedFrames()
    {
        var times = _load.TheHeldFramesMicroseconds.ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(
                _load.FramesWhileTheWriteWasHeld,
                Is.GreaterThanOrEqualTo(FramesTheHoldWaitsFor),
                "frames drawn while completion was held");
            Assert.That(_load.TheHoldWasGivenUp, Is.False, "the hold was given up");
            Assert.That(_load.TheHoldTook, Is.GreaterThan(TimeSpan.Zero), "how long it was held");
            Assert.That(times, Has.Length.GreaterThanOrEqualTo(FramesTheHoldWaitsFor), "times kept");
            Assert.That(times, Has.All.Positive, "every held frame was timed");
        });
    }

    /// <summary>
    /// Each report's picture was written inside the second the accepted capture promises, measured as the
    /// frames bound it: the first frame that finds no capture in flight is the latest the file can have been
    /// closed. A capture that waited for a frame, or one the report never started, would pass that bound.
    /// </summary>
    [Test]
    public void TheScreenshot_OfEachReport_WasWrittenInsideTheCapturesOwnSecond() =>
        Assert.That(
            _load.Counts()["theScreenshotTookMicroseconds.plain"],
            Is.GreaterThan(0).And.LessThanOrEqualTo((long)MomentReportLoad.TheScreenshotsBound.TotalMicroseconds));

    /// <summary>
    /// The frames with no report collecting - the warmed idle report path, where every frame still asks the
    /// report surface what it took of the frame - allocate no byte on the frame thread. A surface that read an
    /// id out of its text, built a set or boxed a key every frame would show its bytes here.
    /// </summary>
    [Test]
    public void IdleFrames_OfTheWarmedReportPath_AllocateNoByteOnTheFrameThread() =>
        Assert.Multiple(() =>
        {
            Assert.That(
                _load.IdleFrames,
                Is.GreaterThanOrEqualTo(FramesBeforeTheFirstPress),
                "idle frames counted");
            Assert.That(_load.BytesOfIdleFrames, Is.Zero, "bytes those frames allocated");
        });

    /// <summary>
    /// The press frame recorded what each part of it cost: the frame's own three stages, the platform's
    /// events pumped, the request begun, the views read and the picture selected, the capture begun, the box
    /// built, the box laid out, the copy of the world queued and the pointer reported over the box. A press
    /// path that opened no zone for a part, or a scene that stopped reporting one, would report nothing for
    /// it, and an agent reading the row could not say which part of a press frame was the slow one. The
    /// window being told text is being typed is left out: a run with no window on screen tells nothing and
    /// reads no time for it, which is the run this test is.
    /// </summary>
    [TestCase("pump")]
    [TestCase("events")]
    [TestCase("begin")]
    [TestCase("picture")]
    [TestCase("capture")]
    [TestCase("box")]
    [TestCase("layout")]
    [TestCase("copy")]
    [TestCase("asked")]
    [TestCase("views")]
    [TestCase("submit")]
    public void ThePress_OfTheFirstReport_RecordsWhatThatPartOfItTook(string part) =>
        Assert.That(_load.Counts()[$"thePressNanoseconds.{part}.plain"], Is.Positive);

    /// <summary>
    /// The parts were taken from the one frame the press was read in: the four that do not overlap fit
    /// together inside the span between the press and the frame that saw the request, which is that frame and
    /// nothing else, and the capture fits inside the picture it belongs to. A scene that summed the zones of
    /// the frames after it - the box is laid out on every frame it stands - would report more than that span,
    /// and a scene that read a later frame's zones would report parts of another frame's work.
    /// </summary>
    [Test]
    public void ThePress_OfTheFirstReport_WasMeasuredInsideTheOneFrameItWasReadIn()
    {
        var counts = _load.Counts();
        var parts = ThePartsOfAPressThatDoNotOverlap.Sum(part => counts[$"thePressNanoseconds.{part}.plain"]);
        var theFrameItWasReadIn = When("the request") - When("the press");

        Assert.Multiple(() =>
        {
            Assert.That(parts, Is.LessThanOrEqualTo((long)theFrameItWasReadIn.TotalNanoseconds), "the parts");
            Assert.That(
                counts["thePressNanoseconds.capture.plain"],
                Is.LessThanOrEqualTo(counts["thePressNanoseconds.picture.plain"]),
                "the capture inside the picture it belongs to");
            Assert.That(counts["thePressFrame.plain"], Is.Positive, "the frame they were taken in");
        });
    }

    /// <summary>
    /// The press frame made no piece of the one-time work a report needs: the thread its picture is written
    /// on and the buffer the pixels come back through were made over the frames before it, a piece a frame.
    /// A preparation taken out of the report's frame step fails this - the press makes both itself - and it
    /// fails by what the frame did, so it says the same on a quiet PC and on a busy one. The count before the
    /// press is asserted too: a zero in the press frame would otherwise also pass for a scene that never
    /// captured anything at all.
    /// </summary>
    [Test]
    public void ThePress_OfTheFirstReport_MadeNoneOfItsOneTimeWorkInItsOwnFrame()
    {
        var counts = _load.Counts();

        Assert.Multiple(() =>
        {
            Assert.That(
                counts["oneTimePiecesBeforeTheFirstPress"],
                Is.EqualTo(PiecesBeforeAPress),
                "the reports folder, the picture's thread and buffer, the box and the system's text input");
            Assert.That(
                counts["thePressMadeForTheFirstTime.plain"], Is.Zero, "pieces the press frame made");
            Assert.That(
                counts["thePressMadeForTheFirstTime.held"], Is.Zero, "pieces the second press frame made");
            Assert.That(
                counts["theBoxsDrawingWasWarmedBeforeTheFirstPress"],
                Is.EqualTo(1),
                "what the box is drawn through was warmed before the press too");
        });
    }

    /// <summary>
    /// The preparation was a piece a frame and not all of it in one, and the scene timed those frames
    /// wherever they fell: they land in the frames the scene draws to stand up, which a bench row does not
    /// time, so leaving them untimed would trade a press hitch for one nothing watches. A frame step that
    /// made everything at once would show one frame here.
    /// </summary>
    [Test]
    public void PreparingFrames_OfTheScene_AreOneFrameAPieceAndTimed() =>
        Assert.Multiple(() =>
        {
            Assert.That(_load.FramesThatPrepared, Is.EqualTo(PiecesBeforeAPress), "one frame a piece");
            Assert.That(_load.TheLongestPreparingFrame, Is.GreaterThan(TimeSpan.Zero), "and each was timed");
        });

    /// <summary>
    /// The pass reports the background's own cost beside the frame times: the bytes the save wrote off the
    /// frame, the bytes the copy took on the simulation thread, and the memory still held once the last file
    /// of the last report is closed. A scene that reported none of them would leave the goal's own numbers
    /// unmeasured.
    /// </summary>
    [Test]
    public void Counts_OfThePass_HoldTheBackgroundsOwnCostBesideTheFrameTimes()
    {
        var counts = _load.Counts();

        Assert.Multiple(() =>
        {
            Assert.That(counts["bytesTheSaveWroteInTheBackground"], Is.Positive, "the save's own bytes");
            Assert.That(counts["bytesTheCopyAllocatedOnTheSimulationThread"], Is.Positive, "the copy's bytes");
            Assert.That(counts["copyOfTheWorldMicroseconds"], Is.Positive, "what the copy took");
            Assert.That(counts.ContainsKey("memoryStillHeldAfterTheLastFileClosed"), Is.True, "memory held");
            Assert.That(counts["gridCells"], Is.EqualTo(GridSide * GridSide), "the grid the save copied");
        });
    }

    /// <summary>
    /// The pass reports how much of its measured frames was each of the two waits the judged times take out,
    /// so a reader can see how much of a window was the GPU and how much the screen's refresh without
    /// watching one. Drawn hidden there is no display to wait for, so that wait is none at all: a scene
    /// reporting the display's wait on a hidden pass would be reporting something it never did.
    /// </summary>
    [Test]
    public void Counts_OfAHiddenPass_HoldBothWaitsWithNoneOfThemTheDisplays()
    {
        var counts = _load.Counts();

        Assert.Multiple(() =>
        {
            Assert.That(counts.ContainsKey("waitedForFramesInFlightMicroseconds"), Is.True, "the GPU's wait");
            Assert.That(
                counts["waitedForTheWindowsNextImageMicroseconds"], Is.Zero, "no display to wait for");
        });
    }

    // When a stage of the first report happened, measured from its press, which is how the flow records it.
    private TimeSpan When(string stage) =>
        _load.Stages
            .Single(step => step.Report == 0 && string.Equals(step.What, stage, StringComparison.Ordinal))
            .After;
}
