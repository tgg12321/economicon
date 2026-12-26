// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Platform;
using Economicon.Reports;
using NUnit.Framework;

namespace Economicon.Moments.Tests;

/// <summary>
/// Starting a moment report from one ordinary bound action in a hosted game: that one press starts one
/// request and holding the key starts no more, that a second press while one is in flight is refused with a
/// reason rather than queued, and that the key the report is on never also acts on the game (goal.md, "One
/// ordinary bound action starts a report in a hosted game").
/// </summary>
/// <remarks>
/// Not run beside another fixture: these tests open a game host and inject input into it, and one process
/// holds one SDL app, whose event queue every host in it reads.
/// </remarks>
[NonParallelizable]
public class MomentReportingTests
{
    /// <summary>
    /// How many frames a request is given before a test that holds its evidence back waits for it to end. A
    /// picture is captured within a frame or two and the copy of the world comes at the simulation's next
    /// boundary, so evidence that was coming has come by here: these frames are what makes the wait that
    /// follows a statement about evidence that never came, and not about evidence that came late.
    /// </summary>
    private const int FramesEvidenceWouldHaveArrivedIn = 16;

    /// <summary>
    /// The wait a request whose evidence is held back is given: long enough that a stage which answers at
    /// all has answered, short enough to stay in the fast tier. What fails the request is the stage that is
    /// never coming, not a wait too short for one that is.
    /// </summary>
    private static readonly TimeSpan LongEnoughForAStageThatAnswers = TimeSpan.FromMilliseconds(200);

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-moment-reporting-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    /// <summary>
    /// The key is the pack's and nobody else's: the engine's own report pack is the only place it is
    /// written down, so the action the surface names resolves to a key once that pack is loaded.
    /// </summary>
    [Test]
    public void ReportAction_WithTheEnginesOwnReportPackLoaded_IsBoundToAKey()
    {
        using var game = new GameThatReportsAMoment(_reports);

        Assert.That(game.TheReportKey, Is.Not.EqualTo(Key.Unknown));
    }

    /// <summary>
    /// The key is one way in and not the only one: a game's own code, and a presentation mod's, asks for a
    /// report through the same surface with no key pressed at all, and gets the same request, the same
    /// folder and the same box asking for the note.
    /// </summary>
    [Test]
    public void AskForAReport_WithNoKeyPressed_BeginsOneRequestAndAsksForTheNote()
    {
        using var game = new GameThatReportsAMoment(_reports);

        game.Reporting.AskForAReport();

        Assert.Multiple(() =>
        {
            Assert.That(game.Reporting.Collecting, Is.Not.Null);
            Assert.That(game.Requests.HowManyAreCollecting, Is.EqualTo(1));
            Assert.That(game.Reporting.Refused, Is.Null);
            Assert.That(game.Box.TheNoteIsBeingTyped, Is.True, "the box is up for the note");
            Assert.That(
                Directory.GetDirectories(_reports), Has.Length.EqualTo(1), "one folder for the one request");
        });
    }

    /// <summary>
    /// One press starts exactly one request, with a folder of its own under the run's reports folder, and
    /// the game never sees the key: the report takes it before the host resolves what a game bound.
    /// </summary>
    [Test]
    public void WhatTheReportTook_OnOnePressOfTheBoundKey_BeginsOneRequest()
    {
        using var game = new GameThatReportsAMoment(_reports);

        game.Press(game.TheReportKey);

        Assert.Multiple(() =>
        {
            Assert.That(game.Reporting.Collecting, Is.Not.Null);
            Assert.That(game.Requests.HowManyAreCollecting, Is.EqualTo(1));
            Assert.That(game.Reporting.Refused, Is.Null);
            Assert.That(
                Directory.GetDirectories(_reports), Has.Length.EqualTo(1), "one folder for one press");
        });
    }

    /// <summary>
    /// Holding the key down repeats it, and a repeat is not a press: a hand resting on the report key
    /// collects one moment and not one a frame, which is what would fill a disk.
    /// </summary>
    [Test]
    public void WhatTheReportTook_WhileTheKeyIsHeld_BeginsNoFurtherRequest()
    {
        using var game = new GameThatReportsAMoment(_reports);

        game.PressAndHold(game.TheReportKey, frames: 8);

        Assert.Multiple(() =>
        {
            Assert.That(game.Requests.HowManyAreCollecting, Is.EqualTo(1));
            Assert.That(Directory.GetDirectories(_reports), Has.Length.EqualTo(1));
            Assert.That(game.Reporting.Refused, Is.Null, "a held key asks for nothing to refuse");
        });
    }

    /// <summary>
    /// The report's key reaches no action the game bound, and every other key still does: the surface takes
    /// its own key out of the frame before the host resolves the bindings, and nothing else.
    /// </summary>
    [Test]
    public void WhatTheReportTook_OfTheFramesKeys_TakesItsOwnKeyAndLeavesTheGamesAlone()
    {
        using var game = new GameThatReportsAMoment(_reports);

        game.Press(game.TheGamesOwnKey);
        var theGameActed = game.Reporting.Collecting is null;
        game.Press(game.TheReportKey);

        Assert.Multiple(() =>
        {
            Assert.That(theGameActed, Is.True, "the game's own key started no report");
            Assert.That(game.Reporting.Collecting, Is.Not.Null, "the report's own key started one");
            Assert.That(
                game.WasPressed(GameThatReportsAMoment.Walking),
                Is.False,
                "the report's key reached no action the game bound");
        });
    }

    /// <summary>
    /// A second press while one request is still collecting is told why there is no second report, and
    /// nothing is queued: no folder is made for it and the one already collecting is left alone.
    /// </summary>
    [Test]
    public void WhatTheReportTook_WithARequestAlreadyCollecting_IsRefusedWithAReasonAndQueuesNothing()
    {
        using var game = new GameThatReportsAMoment(_reports);
        game.Press(game.TheReportKey);
        var first = game.Reporting.Collecting;

        game.Press(game.TheReportKey);

        Assert.Multiple(() =>
        {
            Assert.That(game.Reporting.Refused, Is.Not.Null.And.Not.Empty);
            Assert.That(game.Reporting.Collecting, Is.SameAs(first), "the first request is still the one");
            Assert.That(game.Requests.HowManyAreCollecting, Is.EqualTo(1));
            Assert.That(Directory.GetDirectories(_reports), Has.Length.EqualTo(1));
        });
    }

    /// <summary>
    /// Losing the window's focus lets go of every key held, and the report that is already collecting goes
    /// on: the picture is written and the world copied by threads that need no focus, so a player who
    /// alt-tabs away while his report is being gathered still gets it. The key let go of starts nothing.
    /// </summary>
    [Test]
    public void WhatTheReportTook_WhenTheWindowLosesFocusWhileCollecting_KeepsTheRequestAndStartsNoOther()
    {
        using var game = new GameThatReportsAMoment(_reports);
        game.Host.Injection.PressKey(game.TheReportKey);
        game.Frame();
        var collecting = game.Reporting.Collecting;

        game.Host.Injection.LoseFocus();
        game.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(collecting, Is.Not.Null);
            Assert.That(game.Reporting.Collecting, Is.SameAs(collecting), "the request goes on collecting");
            Assert.That(game.Requests.HowManyAreCollecting, Is.EqualTo(1));
            Assert.That(Directory.GetDirectories(_reports), Has.Length.EqualTo(1));
        });
    }

    /// <summary>
    /// The picture is of the frame the window last showed, selected as the press is read and not after the
    /// player has typed: the report names that frame and the publication its views drew.
    /// </summary>
    [Test]
    public void WhatTheReportTook_OnThePress_SelectsTheFrameTheWindowLastShowed()
    {
        using var game = new GameThatReportsAMoment(_reports);
        var shownBeforeThePress = game.Host.Report.HostFrame;

        game.Press(game.TheReportKey);
        game.Reporting.Submit("the figures went backwards");
        game.FramesUntilTheReportEnds();

        var manifest = File.ReadAllText(
            Path.Combine(game.Reporting.TheReport!.Value.Folder, MomentReport.FileName));
        Assert.Multiple(() =>
        {
            Assert.That(shownBeforeThePress, Is.GreaterThan(0), "a frame had been drawn to take");
            Assert.That(manifest, Does.Contain("\"picture\""));
            Assert.That(
                File.Exists(Path.Combine(game.Reporting.TheReport!.Value.Folder, MomentReport.PictureFileName)),
                Is.True,
                "the window's own frame was written");
        });
    }

    /// <summary>
    /// Submitting the note finishes the report where the surface says it is: the manifest is there, the
    /// save the simulation copied is beside it, and the run is told the request completed.
    /// </summary>
    [Test]
    public void Submit_TheNoteForTheRequestThePressBegan_PublishesTheWholeBundle()
    {
        using var game = new GameThatReportsAMoment(_reports);
        game.Press(game.TheReportKey);

        game.Reporting.Submit("the market cleared at nothing");
        game.FramesUntilTheReportEnds();

        var report = game.Reporting.TheReport;
        Assert.Multiple(() =>
        {
            Assert.That(report, Is.Not.Null);
            Assert.That(report!.Value.Ended, Is.EqualTo(HowAMomentEnded.Published));
            Assert.That(File.Exists(Path.Combine(report.Value.Folder, MomentReport.FileName)), Is.True);
            Assert.That(File.Exists(Path.Combine(report.Value.Folder, MomentReport.SaveFileName)), Is.True);
            Assert.That(game.WorldsCopied, Is.EqualTo(1), "the world was copied once, for this report");
        });
    }

    /// <summary>
    /// Cancelling publishes nothing and leaves nothing: the folder goes, the copy of the world is let go of,
    /// and a later press still gets a report.
    /// </summary>
    [Test]
    public void Cancel_TheRequestThePressBegan_PublishesNothingAndLetsAnotherPressThrough()
    {
        using var game = new GameThatReportsAMoment(_reports);
        game.Press(game.TheReportKey);

        game.Reporting.Cancel();
        game.FramesUntilTheReportEnds();
        var cancelled = game.Reporting.TheReport;
        game.Press(game.TheReportKey);

        Assert.Multiple(() =>
        {
            Assert.That(cancelled!.Value.Ended, Is.EqualTo(HowAMomentEnded.Cancelled));
            Assert.That(Directory.Exists(cancelled.Value.Folder), Is.False, "the folder went with it");
            Assert.That(game.Reporting.Collecting, Is.Not.Null, "a later press still gets a report");
        });
    }

    /// <summary>
    /// A press after the game has been asked to close is refused, not collected: the simulation has been
    /// told to stop, so there is no boundary left for it to copy its world at, and the frame that read the
    /// press goes on drawing as it was.
    /// </summary>
    [Test]
    public void WhatTheReportTook_AfterTheGameWasAskedToClose_IsRefusedAndCollectsNothing()
    {
        using var game = new GameThatReportsAMoment(_reports);
        game.Host.RequestStop();

        game.Press(game.TheReportKey);

        Assert.Multiple(() =>
        {
            Assert.That(game.Reporting.Refused, Is.Not.Null.And.Not.Empty);
            Assert.That(game.Reporting.Collecting, Is.Null);
            Assert.That(Directory.GetDirectories(_reports), Is.Empty, "and no folder was made for it");
        });
    }

    /// <summary>
    /// A request whose evidence never arrives inside the wait the run allows is reported as failed, with the
    /// stage it failed at, and leaves nothing behind. A later press still gets a report, so one stage that
    /// stopped answering does not end reporting for the run.
    /// </summary>
    /// <remarks>
    /// The simulation is held back rather than merely being given a wait too short to answer in: a short
    /// wait fails the request only where the report's own thread reaches it before the frame and the capture
    /// have handed their evidence over, which is a race the PC decides. Held back, the copy of the world is
    /// never coming, and the frames pumped before the wait are what proves it - evidence that was on its way
    /// would have arrived in them.
    /// </remarks>
    [Test]
    public void TheReport_OfARequestWhoseEvidenceNeverCame_IsFailedNamingTheStage()
    {
        using var game = new GameThatReportsAMoment(
            _reports, new MomentReportLimits { EvidenceWait = LongEnoughForAStageThatAnswers });
        game.HoldTheWorldCopyBack();

        game.Press(game.TheReportKey);
        game.Frames(FramesEvidenceWouldHaveArrivedIn);
        game.FramesUntilTheReportEnds();

        var failed = game.Reporting.TheReport;
        Assert.Multiple(() =>
        {
            Assert.That(failed!.Value.Ended, Is.EqualTo(HowAMomentEnded.Failed));
            Assert.That(failed.Value.Stage, Is.Not.Null.And.Not.Empty, "which stage did not answer");
            Assert.That(Directory.Exists(failed.Value.Folder), Is.False, "a failed request leaves nothing");
            Assert.That(game.TheLog(), Does.Contain(failed.Value.Stage!), "the stage is in the diagnostic");
        });
    }

    /// <summary>
    /// A copy of the world belongs to the request it was asked for and to no other. A request given up while
    /// its copy was still being taken leaves that copy to be dropped by the frame that reads it, and the
    /// report pressed meanwhile - which was told on its own press that no copy was coming - publishes with no
    /// save and the reason, never with a world copied for the moment before it (adversary round 1, F2).
    /// </summary>
    [Test]
    public void Submit_AfterTheCopyOfAGivenUpRequestCameBack_PublishesWithNoSaveAndSaysWhy()
    {
        using var game = new GameThatReportsAMoment(_reports);
        game.HoldTheWorldCopyBack();
        game.Press(game.TheReportKey);
        game.Reporting.Cancel();
        game.FramesUntilTheReportEnds();
        game.LetTheWorldBeCopied();

        game.Press(game.TheReportKey);
        game.Reporting.Submit("the figures went backwards");
        game.FramesUntilTheReportEnds();

        var report = game.Reporting.TheReport;
        using var bundle = JsonDocument.Parse(
            File.ReadAllBytes(Path.Combine(report!.Value.Folder, MomentReport.FileName)));
        var save = bundle.RootElement.GetProperty("save");
        Assert.Multiple(() =>
        {
            Assert.That(report.Value.Ended, Is.EqualTo(HowAMomentEnded.Published));
            Assert.That(
                File.Exists(Path.Combine(report.Value.Folder, MomentReport.SaveFileName)),
                Is.False,
                "the copy taken for the request that was given up is no state of this one");
            Assert.That(save.GetProperty("file").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(save.GetProperty("notWritten").GetString(), Is.Not.Null.And.Not.Empty);
        });
    }

    /// <summary>
    /// What the run reports of a request: pending while it collects, then how it ended, with the stage, the
    /// time it took and the folder - and never the note the player typed, which is his and not a
    /// diagnostic's (goal.md, <i>Visibility</i>).
    /// </summary>
    [Test]
    public void TheReport_FromThePressToThePublication_SaysPendingThenHowItEnded_WithoutTheNote()
    {
        const string TheNote = "a secret the diagnostics may not carry";
        using var game = new GameThatReportsAMoment(_reports);
        game.Press(game.TheReportKey);
        var pending = game.Reporting.TheReport;

        game.Reporting.Submit(TheNote);
        game.FramesUntilTheReportEnds();

        var ended = game.Reporting.TheReport;
        Assert.Multiple(() =>
        {
            Assert.That(pending!.Value.Ended, Is.Null, "pending while it collects");
            Assert.That(pending.Value.Id, Is.Not.Empty);
            Assert.That(pending.Value.Folder, Is.Not.Empty);
            Assert.That(ended!.Value.Ended, Is.EqualTo(HowAMomentEnded.Published));
            Assert.That(ended.Value.Elapsed, Is.GreaterThan(TimeSpan.Zero), "how long the request took");
            Assert.That(ended.Value.Stage, Is.Null, "a request that finished failed at no stage");
            Assert.That(game.TheLog(), Does.Not.Contain(TheNote), "the note is in no diagnostic");
            Assert.That(game.TheLog(), Does.Contain(ended.Value.Id), "the request is named in the log");
        });
    }
}
