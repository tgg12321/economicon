// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Reports;
using Economicon.UI;
using NUnit.Framework;

namespace Economicon.Moments.Tests;

/// <summary>
/// What a press would otherwise make in its own frame, made over the frames before it instead: the thread a
/// picture is written on, the buffer a whole window of pixels comes back through, and the note box built,
/// bound, restyled in its theme and laid out. The first press of a run used to make all of it where the player was
/// watching, which is the hitch this goal removes (work/moment-report-frame/goal.md, <c>Done when</c>).
/// </summary>
/// <remarks>
/// Judged by what a frame made and never by a clock: a count is the same on a quiet PC and on one the owner
/// is playing a game on, where a time is not (.claude/rules/performance.md).
/// </remarks>
public class ReportPreparedAheadTests
{
    // Many more than the pieces there are to make, so the preparation is finished well before the press and
    // the count the press is judged by is about the press and not about frames it ran out of.
    private const int FramesBeforeThePress = 16;

    // The folder the reports go in, the capture's thread, a download buffer for each of its two slots and one
    // picture taken and let go, the box built, bound, restyled, laid out and its pointer and focus paths
    // walked, and the window told text is being typed: what a press used to make in the one frame it was
    // read in. Two slots because the warm-up picture holds one of its own
    // (MomentReporting.TheWarmUpPicturesOwnSlot).
    private const int PiecesBeforeAPress = 12;

    // The box's pointer path and its focus path, the two pieces after its layout: a press landing between
    // the layout and these walks is the press this file's last test is about.
    private const int PathsLeftToWalk = 2;

    // The note a player types into the box, which a press landing before the preparation has finished has to
    // keep as surely as one landing after it.
    private const string Typed = "the figures went backwards";

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-moment-prepared-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    /// <summary>
    /// A press that follows those frames makes nothing for the first time: everything its picture needs is
    /// already there. A preparation taken out of the frame step fails this - the press makes the capture's
    /// thread and its download buffer itself - which is the whole point of counting the pieces rather than
    /// timing the frame.
    /// </summary>
    [Test]
    public void AskForAReport_AfterTheFramesBeforeIt_MakesNoPieceOfItsOwnWorkForTheFirstTime()
    {
        using var game = new GameThatReportsAMoment(_reports);
        game.Frames(FramesBeforeThePress);
        var prepared = game.Reporting.OneTimePiecesMade;

        game.Press(game.TheReportKey);
        var madeByThePress = game.Reporting.OneTimePiecesMade - prepared;

        Assert.Multiple(() =>
        {
            Assert.That(
                prepared,
                Is.EqualTo(PiecesBeforeAPress),
                "the reports folder, the picture's thread and buffer, the box and the system's text input");
            Assert.That(madeByThePress, Is.Zero, "pieces the press frame made for the first time");
            Assert.That(game.Reporting.Collecting, Is.Not.Null, "the press began a report");
        });

        // Given up rather than submitted: this test is about the press frame, and a request left open
        // would have the fixture delete the folder it is still being collected into.
        game.Reporting.Cancel();
        game.FramesUntilTheReportEnds();
    }

    /// <summary>
    /// A piece a frame, not all of them in one: the frame step makes at most one, so no frame of the
    /// preparation costs what the press used to. The harness draws one frame as it is built, so that frame
    /// made the first piece and the next frame makes the second.
    /// </summary>
    [Test]
    public void WhatTheReportTook_OverTheFramesBeforeAPress_MakesOnePieceAFrame()
    {
        using var game = new GameThatReportsAMoment(_reports);
        var afterTheFrameItWasBuiltWith = game.Reporting.OneTimePiecesMade;

        game.Frame();
        var afterOneMore = game.Reporting.OneTimePiecesMade;
        game.Frames(PiecesBeforeAPress - 2);
        var afterTheRestOfThem = game.Reporting.OneTimePiecesMade;
        game.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(afterTheFrameItWasBuiltWith, Is.EqualTo(1), "the first frame made one piece");
            Assert.That(afterOneMore, Is.EqualTo(2), "and the next frame the second");
            Assert.That(
                afterTheRestOfThem, Is.EqualTo(PiecesBeforeAPress), "a piece a frame down to the last of them");
            Assert.That(
                game.Reporting.OneTimePiecesMade,
                Is.EqualTo(PiecesBeforeAPress),
                "and the frame after that made nothing, there being nothing left");
        });
    }

    /// <summary>
    /// The box a press shows is the one built before it, and it is a box a note can be typed in: the field
    /// comes up empty and holding the keyboard, and both controls come up live. A preparation that bound the
    /// box with the words of a report already written, or left its controls dead as a box standing down
    /// leaves them, would show the player a box he cannot use.
    /// </summary>
    [Test]
    public void AskForAReport_ShowingTheBoxBuiltBeforeIt_ComesUpEmptyWithBothControlsLive()
    {
        using var game = new GameThatReportsAMoment(_reports);
        game.Frames(FramesBeforeThePress);

        game.Press(game.TheReportKey);

        Assert.Multiple(() =>
        {
            Assert.That(game.Box.IsOpen, Is.True, "the box is over the game");
            Assert.That(game.Box.TheNoteIsBeingTyped, Is.True, "and a note is being typed in it");
            Assert.That(game.Box.TheNote(), Is.Empty, "the field came up empty");
            Assert.That(
                game.Box.Tree.Focused,
                Is.EqualTo(game.Box.Tree.WidgetOf(NoteBox.Field)),
                "and holding the keyboard");
            Assert.That(ThatControlIsLive(game, NoteBox.Submit), Is.True, "submit is live");
            Assert.That(ThatControlIsLive(game, NoteBox.Cancel), Is.True, "cancel is live");
        });

        game.Reporting.Cancel();
        game.FramesUntilTheReportEnds();
    }

    /// <summary>
    /// A box shown before the whole of it was built is built by the press itself, as one that was never
    /// prepared is, and nothing is prepared after that: the pieces a box makes once were made in that press,
    /// so a frame of the warmed path that went on making them would be preparing what is already there.
    /// </summary>
    [Test]
    public void AskForAReport_BeforeThePreparationWasDone_MakesTheRestItselfAndPreparesNoMoreAfterIt()
    {
        using var game = new GameThatReportsAMoment(_reports);

        game.Press(game.TheReportKey);
        var madeByThePressFrame = game.Reporting.OneTimePiecesMade;
        game.Reporting.Cancel();
        game.FramesUntilTheReportEnds();

        Assert.Multiple(() =>
        {
            Assert.That(game.Box.IsOpen, Is.True, "the press built and showed a box of its own");
            Assert.That(
                game.Reporting.OneTimePiecesMade,
                Is.EqualTo(madeByThePressFrame),
                "and the frames after it made no piece of the box the press had already built");
        });
    }

    /// <summary>
    /// The pointer and focus paths over the box are walked before the press too, and walking them leaves the
    /// box as they found it: nothing is on view, no control is under the pointer, the keyboard is on nothing
    /// and both are still the game's. A preparation that reported a pointer over one of the controls would
    /// show the player a box that came up with a button already lit; one that left the field holding the
    /// keyboard would take the letters a player typed at his game into a box he cannot see.
    /// </summary>
    [Test]
    public void PrepareOnePiece_WalkingTheBoxsPointerAndFocusPaths_LeavesTheBoxAsItFoundIt()
    {
        using var game = new GameThatReportsAMoment(_reports);

        game.Frames(FramesBeforeThePress);

        Assert.Multiple(() =>
        {
            Assert.That(game.Box.IsOpen, Is.False, "the box prepared is not over the game");
            Assert.That(game.Box.Tree.PointerIsTaken, Is.False, "and the pointer is still the game's");
            Assert.That(
                game.Box.Tree.IsHovered(game.Box.Tree.WidgetOf(NoteBox.Submit)),
                Is.False,
                "submit is not under the pointer");
            Assert.That(
                game.Box.Tree.IsHovered(game.Box.Tree.WidgetOf(NoteBox.Cancel)),
                Is.False,
                "and neither is cancel");
            Assert.That(
                game.Box.Tree.Focused,
                Is.EqualTo(WidgetTree.NoWidget),
                "the keyboard is on nothing: no field a player cannot see is waiting for his letters");
            Assert.That(game.Box.Tree.KeyboardIsTaken, Is.False, "and the keyboard is still the game's");
        });
    }

    /// <summary>
    /// A press read on the very frame the preparation takes its warm-up picture still gets a picture of its
    /// own. The preparation runs first in a frame and the press is read after it, so that one frame holds
    /// both captures at once; a run whose reports keep one slot and lent it to the warm-up picture would
    /// have had none left for the press, and the report a player asked for would carry no picture of the
    /// moment he asked about - which is the whole of what a report is for
    /// (work/moment-report-frame/goal.md, "Done when").
    /// </summary>
    [Test]
    public void AskForAReport_OnTheFrameTheWarmUpPictureIsTaken_StillTakesAPictureOfItsOwn()
    {
        using var game = new GameThatReportsAMoment(_reports);

        // The picture is the piece after the last of the capture's own, so the next frame takes it.
        game.FramesUntilEveryPieceOfACaptureIsMade();
        game.Press(game.TheReportKey);
        game.Reporting.Submit("the figures went backwards");
        game.FramesUntilTheReportEnds();

        Assert.Multiple(() =>
        {
            Assert.That(
                File.Exists(Path.Combine(game.Reporting.TheReport!.Value.Folder, MomentReport.PictureFileName)),
                Is.True,
                "the picture of the frame he pressed on is in his report");
        });
    }

    // Whether one of the box's controls answers the player, which is what a box that can be used has.
    private static bool ThatControlIsLive(GameThatReportsAMoment game, string control) =>
        game.Box.Tree.StateOf<ButtonWidget>(game.Box.Tree.WidgetOf(control)).Enabled;

    /// <summary>
    /// A press that lands after the box has been laid out ahead but before its paths have been walked still
    /// keeps the note the player types, and no piece is made over the frames of the box it opened. Every
    /// piece is there to pay for the first press, and that press has now paid for whatever was left - but a
    /// piece made on a frame after it reaches into a box the player is already typing in. The box's own
    /// pieces walk its paths and put them back as they found them, leaving the keyboard on nothing
    /// (NoteBox.GiveTheFieldTheKeyboardAhead), which takes it off the field the note goes in; the window is
    /// then no longer told that text is being typed and the system's text is dropped at the next pump. The
    /// bug this catches: a press in those two frames - which a run pressing the key within its first dozen
    /// frames can land in, as every capture of the sample scene does - carried an empty note.
    /// </summary>
    [Test]
    public void AskForAReport_WithTheBoxsOwnPathsLeftToWalk_KeepsTheNoteAndMakesNoPieceAfterThePress()
    {
        using var game = new GameThatReportsAMoment(_reports);
        game.FramesUntilThePiecesMadeAre(PiecesBeforeAPress - PathsLeftToWalk - 1);
        var madeByThePress = game.Reporting.OneTimePiecesMade;

        game.Press(game.TheReportKey);
        game.Type(Typed);

        Assert.Multiple(() =>
        {
            Assert.That(
                madeByThePress,
                Is.LessThan(PiecesBeforeAPress),
                "the press landed with the box's own paths still to walk");
            Assert.That(game.Box.Tree.KeyboardIsTaken, Is.True, "the field still holds the keyboard");
            Assert.That(game.Box.TheNote(), Is.EqualTo(Typed), "the note the player typed");
        });

        game.Reporting.Cancel();
        game.FramesUntilTheReportEnds();
    }
}
