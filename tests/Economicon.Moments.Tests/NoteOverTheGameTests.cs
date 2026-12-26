// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Reports;
using NUnit.Framework;

namespace Economicon.Moments.Tests;

/// <summary>
/// Typing a moment's note over a running game: the press opens the box, what the system says was typed lands
/// in it and not in the game, the two controls finish or give up the report, and ordinary input routing comes
/// back the moment the note is gone (goal.md, "One ordinary bound action starts a report in a hosted game").
/// </summary>
/// <remarks>
/// Not run beside another fixture: these tests open a game host and inject input into it, and one process
/// holds one SDL app, whose event queue every host in it reads.
/// </remarks>
[NonParallelizable]
public class NoteOverTheGameTests
{
    // Big enough for the whole box to stand inside the window, because a control the window cuts off is a
    // control no click can land on (Economicon.UI.InputRefusal.Covered).
    private const int WindowWideEnoughForTheBox = 640;

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-moment-note-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    [Test]
    public void Press_OfTheReportKey_OpensTheBoxAskingForTheNote()
    {
        using var game = new GameThatReportsAMoment(_reports, windowSize: WindowWideEnoughForTheBox);

        game.Press(game.TheReportKey);

        Assert.Multiple(() =>
        {
            Assert.That(game.Box.IsOpen, Is.True);
            Assert.That(game.Box.TheNoteIsBeingTyped, Is.True);
            Assert.That(game.Box.WhatItSaid(), Is.Not.Empty, "it says what it is asking for");
        });
    }

    /// <summary>
    /// The system sends typed text only to a window that asked for it, so a box that never asked would see
    /// nothing of what was typed: the text the player sends arrives through the platform's own text events
    /// and lands on the field, never on the physical keys the bindings name.
    /// </summary>
    [Test]
    public void TypedText_WhileTheBoxIsOpen_LandsInTheFieldThroughThePlatformsTextEvents()
    {
        using var game = new GameThatReportsAMoment(_reports, windowSize: WindowWideEnoughForTheBox);
        game.Press(game.TheReportKey);

        game.Type("the mill stalled");

        Assert.That(game.Box.TheNote(), Is.EqualTo("the mill stalled"));
    }

    [Test]
    public void TypedText_WithCharactersOutsideTheBasicPlane_IsSubmittedExactlyAsItWasTyped()
    {
        const string Typed = "the \U0001F3ED stalled \U0001D11E";
        using var game = new GameThatReportsAMoment(_reports, windowSize: WindowWideEnoughForTheBox);
        game.Press(game.TheReportKey);
        var folder = game.Reporting.Collecting!.Report.Folder;

        game.Type(Typed);
        game.ClickTheBoxsControl(NoteBox.Submit);
        game.FramesUntilTheReportEnds();

        Assert.That(TheNoteIn(folder), Is.EqualTo(Typed));
    }

    /// <summary>
    /// While the note is being typed every key and the pointer over the box are the box's: the host is told
    /// so, and so neither the letters of the note nor a click on a control reaches an action the game bound.
    /// </summary>
    [Test]
    public void WhatTheReportTook_WhileTheNoteIsBeingTyped_LeavesTheGamesOwnKeyAlone()
    {
        using var game = new GameThatReportsAMoment(_reports, windowSize: WindowWideEnoughForTheBox);
        game.Press(game.TheReportKey);

        game.PressAndHold(game.TheGamesOwnKey, 0);

        Assert.That(game.WasPressed(GameThatReportsAMoment.Walking), Is.False);
    }

    [Test]
    public void WhatTheReportTook_OnceTheNoteIsSubmitted_LetsTheGamesOwnKeyThroughAgain()
    {
        using var game = new GameThatReportsAMoment(_reports, windowSize: WindowWideEnoughForTheBox);
        game.Press(game.TheReportKey);
        game.Type("the mill stalled");
        game.ClickTheBoxsControl(NoteBox.Submit);

        game.PressAndHold(game.TheGamesOwnKey, 0);

        Assert.That(game.WasPressed(GameThatReportsAMoment.Walking), Is.True);
    }

    [Test]
    public void WhatTheReportTook_OnceTheNoteIsCancelled_LetsTheGamesOwnKeyThroughAgain()
    {
        using var game = new GameThatReportsAMoment(_reports, windowSize: WindowWideEnoughForTheBox);
        game.Press(game.TheReportKey);
        game.ClickTheBoxsControl(NoteBox.Cancel);

        game.PressAndHold(game.TheGamesOwnKey, 0);

        Assert.That(game.WasPressed(GameThatReportsAMoment.Walking), Is.True);
    }

    [Test]
    public void ClickTheBoxsControl_Submit_PublishesTheWholeBundleWithTheNoteItWasTyped()
    {
        using var game = new GameThatReportsAMoment(_reports, windowSize: WindowWideEnoughForTheBox);
        game.Press(game.TheReportKey);
        var folder = game.Reporting.Collecting!.Report.Folder;

        game.Type("the mill stalled");
        game.ClickTheBoxsControl(NoteBox.Submit);
        game.FramesUntilTheReportEnds();

        Assert.Multiple(() =>
        {
            Assert.That(game.Reporting.TheReport!.Value.Ended, Is.EqualTo(HowAMomentEnded.Published));
            Assert.That(TheNoteIn(folder), Is.EqualTo("the mill stalled"));
        });
    }

    /// <summary>
    /// Submitting shows where the report went, which is the one thing the player has to be told: the folder
    /// the bundle is in, said in the box that took his note.
    /// </summary>
    [Test]
    public void ClickTheBoxsControl_Submit_ShowsWhereTheReportWent()
    {
        using var game = new GameThatReportsAMoment(_reports, windowSize: WindowWideEnoughForTheBox);
        game.Press(game.TheReportKey);
        var folder = game.Reporting.Collecting!.Report.Folder;

        game.Type("the mill stalled");
        game.ClickTheBoxsControl(NoteBox.Submit);
        game.FramesUntilTheReportEnds();

        Assert.Multiple(() =>
        {
            Assert.That(game.Box.IsOpen, Is.True, "the box stands until its last word has been read");
            Assert.That(game.Box.WhatItSaid(), Does.Contain(folder));
        });
    }

    [Test]
    public void ClickTheBoxsControl_Cancel_PublishesNothingAndSaysSo()
    {
        using var game = new GameThatReportsAMoment(_reports, windowSize: WindowWideEnoughForTheBox);
        game.Press(game.TheReportKey);

        game.ClickTheBoxsControl(NoteBox.Cancel);
        game.FramesUntilTheReportEnds();

        Assert.Multiple(() =>
        {
            Assert.That(game.Reporting.TheReport!.Value.Ended, Is.EqualTo(HowAMomentEnded.Cancelled));
            // Waited for, not read once: the capture of a request that was given up closes its own file on
            // its own thread and takes the folder with it, which can be after the report thread has already
            // said the request ended (Economicon.Reports.MomentBeingCollected.PictureWritten).
            Assert.That(
                SpinWait.SpinUntil(() => Directory.GetDirectories(_reports).Length == 0, 5_000),
                Is.True,
                "nothing of the report was left behind");
            Assert.That(game.Box.WhatItSaid(), Is.Not.Empty);
        });
    }

    [Test]
    public void TheBox_OnceItsLastWordHasStood_ClosesAndLeavesTheGameDrawingAsItWas()
    {
        using var game = new GameThatReportsAMoment(_reports, windowSize: WindowWideEnoughForTheBox);
        game.Press(game.TheReportKey);
        game.ClickTheBoxsControl(NoteBox.Cancel);
        game.FramesUntilTheReportEnds();

        game.Clock.Move(NoteBox.HowLongItsLastWordStands);
        game.Frame();

        Assert.That(game.Box.IsOpen, Is.False);
    }

    /// <summary>
    /// A press that gets no report has no box open to be told why, so the box opens to say the refusal: a
    /// player who pressed the key and saw nothing happen would otherwise learn nothing at all.
    /// </summary>
    [Test]
    public void Press_AfterTheGameHasBeenAskedToClose_SaysTheRefusalInTheBox()
    {
        using var game = new GameThatReportsAMoment(_reports, windowSize: WindowWideEnoughForTheBox);
        game.Host.RequestStop();

        game.Press(game.TheReportKey);

        Assert.Multiple(() =>
        {
            Assert.That(game.Reporting.Refused, Is.Not.Null);
            Assert.That(game.Box.IsOpen, Is.True);
            Assert.That(game.Box.WhatItSaid(), Is.EqualTo(game.Reporting.Refused));
            Assert.That(game.Box.TheNoteIsBeingTyped, Is.False, "no note is asked for a refused press");
        });
    }

    /// <summary>
    /// A second press while a note is being typed is refused, and the box is left exactly as it was: the
    /// note the player has typed so far is his, and a refusal that wiped it would lose what he wrote.
    /// </summary>
    [Test]
    public void Press_WhileTheNoteIsBeingTyped_LeavesWhatWasTypedStanding()
    {
        using var game = new GameThatReportsAMoment(_reports, windowSize: WindowWideEnoughForTheBox);
        game.Press(game.TheReportKey);
        game.Type("the mill stalled");

        game.Press(game.TheReportKey);

        Assert.Multiple(() =>
        {
            Assert.That(game.Reporting.Refused, Is.Not.Null);
            Assert.That(game.Box.TheNoteIsBeingTyped, Is.True);
            Assert.That(game.Box.TheNote(), Is.EqualTo("the mill stalled"));
        });
    }

    /// <summary>
    /// A report asked for while the box from the one before it is still standing starts a note of its own:
    /// the box is built again, so nothing of the last report's word or note is left in it.
    /// </summary>
    [Test]
    public void Press_WhileTheBoxStillStandsWithItsLastWord_AsksForANewNote()
    {
        using var game = new GameThatReportsAMoment(_reports, windowSize: WindowWideEnoughForTheBox);
        game.Press(game.TheReportKey);
        game.Type("the mill stalled");
        game.ClickTheBoxsControl(NoteBox.Submit);
        game.FramesUntilTheReportEnds();

        game.Press(game.TheReportKey);

        Assert.Multiple(() =>
        {
            Assert.That(game.Reporting.Collecting, Is.Not.Null, "a second report was begun");
            Assert.That(game.Box.TheNoteIsBeingTyped, Is.True);
            Assert.That(game.Box.TheNote(), Is.Empty);
        });
    }

    /// <summary>
    /// The pointer's own way in: a click on the submit control finishes the report, and the button it was
    /// clicked with reaches no action the game bound it to, because the box is what the pointer was over.
    /// </summary>
    [Test]
    public void PressTheMouseOn_Submit_FinishesTheReportAndReachesNoActionTheGameBound()
    {
        using var game = new GameThatReportsAMoment(_reports, windowSize: WindowWideEnoughForTheBox);
        game.Press(game.TheReportKey);
        var folder = game.Reporting.Collecting!.Report.Folder;
        game.Type("the mill stalled");

        game.PressTheMouseOn(NoteBox.Submit);
        var theGameSawTheButton = game.WasPressed(GameThatReportsAMoment.Selecting);
        game.LetTheMouseGo();
        game.FramesUntilTheReportEnds();

        Assert.Multiple(() =>
        {
            Assert.That(theGameSawTheButton, Is.False, "the button the box was clicked with was the box's");
            Assert.That(game.Reporting.TheReport!.Value.Ended, Is.EqualTo(HowAMomentEnded.Published));
            Assert.That(TheNoteIn(folder), Is.EqualTo("the mill stalled"));
        });
    }

    /// <summary>
    /// The pointer away from the box is the game's, even while a note is being typed: the box takes the
    /// pointer over its own widgets and nothing else, which is also what makes the test above say something.
    /// </summary>
    [Test]
    public void PressTheMouse_AwayFromTheBox_ReachesTheActionTheGameBoundItTo()
    {
        using var game = new GameThatReportsAMoment(_reports, windowSize: WindowWideEnoughForTheBox);
        game.Press(game.TheReportKey);

        game.PressTheMouseAt(1, 1);

        Assert.That(game.WasPressed(GameThatReportsAMoment.Selecting), Is.True);
    }

    /// <summary>
    /// A note is bounded, and what is typed past the bound is refused rather than cutting a character in
    /// half or making a bundle no reader will take (<see cref="MomentReport.MostNoteCharacters"/>).
    /// </summary>
    [Test]
    public void TypedText_PastTheLengthANoteMayBe_IsKeptToTheBoundAndStillSubmitted()
    {
        var tooLong = new string('a', MomentReport.MostNoteCharacters + 64);
        using var game = new GameThatReportsAMoment(_reports, windowSize: WindowWideEnoughForTheBox);
        game.Press(game.TheReportKey);
        var folder = game.Reporting.Collecting!.Report.Folder;

        game.Type(tooLong);
        game.ClickTheBoxsControl(NoteBox.Submit);
        game.FramesUntilTheReportEnds();

        Assert.Multiple(() =>
        {
            Assert.That(game.Reporting.TheReport!.Value.Ended, Is.EqualTo(HowAMomentEnded.Published));
            Assert.That(TheNoteIn(folder), Has.Length.EqualTo(MomentReport.MostNoteCharacters));
        });
    }

    private static string TheNoteIn(string folder)
    {
        using var read = File.OpenRead(Path.Combine(folder, "moment.json"));
        using var manifest = System.Text.Json.JsonDocument.Parse(read);
        return manifest.RootElement.GetProperty("note").GetString() ?? string.Empty;
    }
}
