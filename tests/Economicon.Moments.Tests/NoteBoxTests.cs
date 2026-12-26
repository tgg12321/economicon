// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using Economicon.UI;
using NUnit.Framework;

namespace Economicon.Moments.Tests;

/// <summary>
/// The box the note is typed in, built out of the report pack's own layout files: what it shows, what is
/// typed into it, what its two controls ask for, and how long its last word stands once the note is gone.
/// Nothing here drives a game: the box is the screen, and <see cref="MomentReportingTests"/> is where a
/// press of the key opens it over a running frame.
/// </summary>
public class NoteBoxTests
{
    private const int Width = 640;
    private const int Height = 360;

    private LoadedReportPack _pack = null!;

    [SetUp]
    public void ReadTheReportPack()
    {
        _pack = LoadedReportPack.Read();
        Assert.That(_pack.Load.Errors, Is.Empty, _pack.Faults());
    }

    [Test]
    public void AskForANote_FromTheReportPacksLayoutFiles_ShowsAFieldAndTheTwoControls()
    {
        var box = _pack.Box();

        box.AskForANote();

        Assert.Multiple(() =>
        {
            Assert.That(box.IsOpen, Is.True);
            Assert.That(box.Tree.WidgetOf(NoteBox.Field), Is.Not.EqualTo(WidgetTree.NoWidget), "the field");
            Assert.That(box.Tree.WidgetOf(NoteBox.Submit), Is.Not.EqualTo(WidgetTree.NoWidget), "submit");
            Assert.That(box.Tree.WidgetOf(NoteBox.Cancel), Is.Not.EqualTo(WidgetTree.NoWidget), "cancel");
        });
    }

    [Test]
    public void AskForANote_Opening_GivesTheKeyboardToTheFieldSoTypingLandsInIt()
    {
        var box = _pack.Box();

        box.AskForANote();

        Assert.That(box.Tree.Focused, Is.EqualTo(box.Tree.WidgetOf(NoteBox.Field)));
    }

    [Test]
    public void TheNote_AfterTypingAndEditingInTheBox_IsWhatStandsInTheField()
    {
        var box = _pack.Box();
        box.AskForANote();

        box.Type("the mill stalled");
        box.Type("!");
        box.Edit(EditAction.DeleteBack, new InMemoryClipboard());

        Assert.That(box.TheNote(), Is.EqualTo("the mill stalled"));
    }

    // A note is kept as UTF-16 and a character outside the basic plane is two of those units, so a field that
    // counted characters rather than units, or cut one in half, would come out of here scrambled.
    [Test]
    public void TheNote_WithCharactersOutsideTheBasicPlane_IsWhatWasTypedToTheUnit()
    {
        var box = _pack.Box();
        box.AskForANote();
        const string outsideTheBasicPlane = "the \U0001F3ED stalled \U0001D11E";

        box.Type(outsideTheBasicPlane);

        Assert.That(box.TheNote(), Is.EqualTo(outsideTheBasicPlane));
    }

    [Test]
    public void TakeWhatWasAsked_AfterTheSubmitControlIsClicked_IsToSubmitAndIsAskedOnlyOnce()
    {
        var box = this.OpenAndLaidOut();

        _ = box.ClickAndGiveWhatIsBound(NoteBox.Submit);

        Assert.Multiple(() =>
        {
            Assert.That(box.TakeWhatWasAsked(), Is.EqualTo(WhatThePlayerAsked.ToSubmit));
            Assert.That(box.TakeWhatWasAsked(), Is.EqualTo(WhatThePlayerAsked.Nothing));
        });
    }

    [Test]
    public void TakeWhatWasAsked_AfterTheCancelControlIsClicked_IsToCancel()
    {
        var box = this.OpenAndLaidOut();

        _ = box.ClickAndGiveWhatIsBound(NoteBox.Cancel);

        Assert.That(box.TakeWhatWasAsked(), Is.EqualTo(WhatThePlayerAsked.ToCancel));
    }

    // Tab reaches the controls and Return presses whichever one holds the keyboard, both out of the pack that
    // binds them: a box that answered the pointer alone would leave a player who never takes his hands off
    // the keyboard no way to submit.
    [Test]
    public void TakeWhatWasAsked_AfterTheFocusMovesToSubmitAndItIsActivated_IsToSubmit()
    {
        var box = this.OpenAndLaidOut();

        while (box.Tree.Focused != box.Tree.WidgetOf(NoteBox.Submit))
        {
            box.NavigateAndGiveWhatIsBound(NavigationAction.FocusTheNext);
        }

        box.NavigateAndGiveWhatIsBound(NavigationAction.Activate);

        Assert.That(box.TakeWhatWasAsked(), Is.EqualTo(WhatThePlayerAsked.ToSubmit));
    }

    [Test]
    public void Says_WhileTheNoteWasBeingTyped_ShowsItAndTakesTheKeyboardNoMore()
    {
        var box = this.OpenAndLaidOut();
        box.Type("the mill stalled");

        box.Says("Writing your report.");

        Assert.Multiple(() =>
        {
            Assert.That(box.TheNoteIsBeingTyped, Is.False);
            Assert.That(box.IsOpen, Is.True, "the box still shows what it said");
            Assert.That(box.WhatItSaid(), Is.EqualTo("Writing your report."));
        });
    }

    [Test]
    public void CloseWhenItsLastWordHasStood_BeforeThatTimeHasPassed_LeavesTheBoxShowing()
    {
        var clock = new MovingClock();
        var box = _pack.Box(clock);
        box.AskForANote();
        box.ItsLastWord("Your report is in moments/moment-1.");

        clock.Move(NoteBox.HowLongItsLastWordStands - TimeSpan.FromMilliseconds(1));
        box.CloseWhenItsLastWordHasStood();

        Assert.That(box.IsOpen, Is.True);
    }

    [Test]
    public void CloseWhenItsLastWordHasStood_OnceThatTimeHasPassed_ClosesTheBox()
    {
        var clock = new MovingClock();
        var box = _pack.Box(clock);
        box.AskForANote();
        box.ItsLastWord("Your report is in moments/moment-1.");

        clock.Move(NoteBox.HowLongItsLastWordStands);
        box.CloseWhenItsLastWordHasStood();

        Assert.That(box.IsOpen, Is.False);
    }

    // The box is told how long to stand only once its last word is said: a player typing a long note is not
    // interrupted by a box that closed itself under his hands.
    [Test]
    public void CloseWhenItsLastWordHasStood_WhileTheNoteIsStillBeingTyped_LeavesTheBoxOpen()
    {
        var clock = new MovingClock();
        var box = _pack.Box(clock);
        box.AskForANote();

        clock.Move(NoteBox.HowLongItsLastWordStands * 10);
        box.CloseWhenItsLastWordHasStood();

        Assert.Multiple(() =>
        {
            Assert.That(box.IsOpen, Is.True);
            Assert.That(box.TheNoteIsBeingTyped, Is.True);
        });
    }

    [Test]
    public void AskForANote_AfterOneWasSubmitted_StartsWithAnEmptyField()
    {
        var box = this.OpenAndLaidOut();
        box.Type("the mill stalled");
        box.ItsLastWord("Your report is in moments/moment-1.");

        box.AskForANote();

        Assert.Multiple(() =>
        {
            Assert.That(box.TheNote(), Is.Empty);
            Assert.That(box.TheNoteIsBeingTyped, Is.True);
        });
    }

    // Nothing is coming after a word the box said while it was being typed in, so a box that only said one
    // would stand on the screen for the rest of the run.
    [Test]
    public void CloseWhenItsLastWordHasStood_AfterAWordWithSomethingComingAfterIt_LeavesTheBoxShowing()
    {
        var clock = new MovingClock();
        var box = _pack.Box(clock);
        box.AskForANote();
        box.Says("Writing your report.");

        clock.Move(NoteBox.HowLongItsLastWordStands * 10);
        box.CloseWhenItsLastWordHasStood();

        Assert.That(box.IsOpen, Is.True);
    }

    // A press that got no report at all has no box open to be told why, so the box opens to say it and
    // stands its time like any last word.
    [Test]
    public void ItsLastWord_WithNoBoxOpen_OpensOneToSayItAndStandsItsTime()
    {
        var clock = new MovingClock();
        var box = _pack.Box(clock);

        box.ItsLastWord("A report of this moment is already being collected.");

        Assert.Multiple(() =>
        {
            Assert.That(box.IsOpen, Is.True);
            Assert.That(box.TheNoteIsBeingTyped, Is.False);
            Assert.That(box.WhatItSaid(), Is.EqualTo("A report of this moment is already being collected."));
        });
        clock.Move(NoteBox.HowLongItsLastWordStands);
        box.CloseWhenItsLastWordHasStood();
        Assert.That(box.IsOpen, Is.False, "it stood its time and closed");
    }

    [Test]
    public void Says_WithNoBoxOpen_OpensNone()
    {
        var box = _pack.Box();

        box.Says("Writing your report.");

        Assert.That(box.IsOpen, Is.False);
    }

    private NoteBox OpenAndLaidOut()
    {
        var box = _pack.Box();
        box.AskForANote();

        // A click is tested against the boxes of a laid-out screen, as a host lays the box out in its
        // interface step before it reports the pointer.
        box.LayOut(Width, Height);
        return box;
    }
}
