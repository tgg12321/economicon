// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What typing, an input method and the editing keys do to a text field on a screen, with no window
/// anywhere: text and every edit reach the widget that holds the keyboard and nothing else, the caret keys
/// move inside the text rather than off the field, and a field the player leaves keeps no half-composed
/// text.
/// </summary>
[TestFixture]
internal sealed class TextFieldKeyboardTests
{
    private const int Screen = 200;
    private const int PixelSize = 4;
    private const string Text = "grain depot";

    private WidgetTree _tree = null!;
    private TextFieldWidget _field = null!;
    private InMemoryClipboard _clipboard = null!;
    private int _widget;
    private int _button;

    [SetUp]
    public void BuildTheScreen()
    {
        _tree = new WidgetTree();
        var face = new FixedAdvanceFontFace();
        _field = new TextFieldWidget(face, PixelSize);
        _clipboard = new InMemoryClipboard();
        _widget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.TextField),
            new WidgetLayout { Height = 20, Grow = 0, Width = Screen },
            _field);
        _button = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Height = 20, Width = Screen },
            new ButtonWidget("elsewhere", face, PixelSize));
        _field.Editable.Show(Text);
        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void Type_IntoTheFieldThatHoldsTheKeyboard_PutsTheTextInWhereTheCaretStands()
    {
        _tree.Focus(_widget);
        _field.Editable.Move(CaretStep.ToTheStart, extendingTheSelection: false);

        var took = _tree.Type("x");

        Assert.Multiple(() =>
        {
            Assert.That(took, Is.EqualTo(_widget));
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo("xgrain depot"));
            Assert.That(_field.Editable.Caret, Is.EqualTo(1));
        });
    }

    // A button holding the focus is navigated by keys and never typed into, so a stray text event - the tail
    // of a commit arriving a frame after the player left the field - changes nothing on the screen.
    [Test]
    public void Type_WhileAWidgetThatDoesNotReadTheKeyboardHoldsIt_ReachesNoWidget()
    {
        _tree.Focus(_button);

        var took = _tree.Type("x");

        Assert.Multiple(() =>
        {
            Assert.That(took, Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo(Text));
        });
    }

    [Test]
    public void Type_WithNothingAtAllFocused_ReachesNoWidget()
    {
        _tree.FocusNothing();

        Assert.Multiple(() =>
        {
            Assert.That(_tree.Type("x"), Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(_tree.Compose("x", caret: -1), Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(_tree.Edit(EditAction.DeleteBack, _clipboard), Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo(Text));
        });
    }

    [Test]
    public void Type_OverASelection_PutsTheTextInPlaceOfIt()
    {
        _tree.Focus(_widget);
        _tree.Edit(EditAction.SelectAll, _clipboard);

        _tree.Type("x");

        Assert.That(_field.Editable.Text.ToString(), Is.EqualTo("x"));
    }

    [Test]
    public void Navigate_TheLeftArrowInAField_MovesTheCaretOneCharacterAndStaysInTheField()
    {
        _tree.Focus(_widget);

        var took = _tree.Navigate(NavigationAction.MoveLeft);

        Assert.Multiple(() =>
        {
            Assert.That(took, Is.EqualTo(_widget), "the key stayed inside the field");
            Assert.That(_field.Editable.Caret, Is.EqualTo(Text.Length - 1));
            Assert.That(_field.Editable.HasSelection, Is.False);
        });
    }

    [Test]
    public void Navigate_HomeThenEndInAField_ReachesEachEndOfTheText()
    {
        _tree.Focus(_widget);

        _tree.Navigate(NavigationAction.MoveToTheFirst);
        var atTheStart = _field.Editable.Caret;
        _tree.Navigate(NavigationAction.MoveToTheLast);

        Assert.Multiple(() =>
        {
            Assert.That(atTheStart, Is.Zero);
            Assert.That(_field.Editable.Caret, Is.EqualTo(Text.Length));
        });
    }

    // One line of text has nothing above or below it, so those keys are left to whatever holds the field.
    [TestCase(NavigationAction.MoveUp)]
    [TestCase(NavigationAction.MoveDown)]
    [TestCase(NavigationAction.MoveUpAPage)]
    [TestCase(NavigationAction.MoveDownAPage)]
    [TestCase(NavigationAction.Activate)]
    public void Navigate_AKeyAFieldHasNothingToDoWith_IsLeftToTheHost(NavigationAction action)
    {
        _tree.Focus(_widget);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.Navigate(action), Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(_field.Editable.Caret, Is.EqualTo(Text.Length), "and moved nothing");
        });
    }

    [Test]
    public void Edit_ExtendLeftThenExtendLeftAgain_SelectsTwoCharacters()
    {
        _tree.Focus(_widget);

        _tree.Edit(EditAction.ExtendLeft, _clipboard);
        _tree.Edit(EditAction.ExtendLeft, _clipboard);

        Assert.That(_field.Editable.SelectedText.ToString(), Is.EqualTo("ot"));
    }

    [Test]
    public void Edit_AWordStepLeftAndThenTheSameExtending_StepsOverWholeWords()
    {
        _tree.Focus(_widget);

        _tree.Edit(EditAction.MoveWordLeft, _clipboard);
        var afterTheStep = _field.Editable.Caret;
        _tree.Edit(EditAction.ExtendWordLeft, _clipboard);

        Assert.Multiple(() =>
        {
            Assert.That(afterTheStep, Is.EqualTo("grain ".Length), "the start of the word it was in");
            Assert.That(_field.Editable.SelectedText.ToString(), Is.EqualTo("grain "));
        });
    }

    [Test]
    public void Edit_ExtendToTheFirst_SelectsEverythingBackToTheStart()
    {
        _tree.Focus(_widget);

        _tree.Edit(EditAction.ExtendToTheFirst, _clipboard);

        Assert.That(_field.Editable.SelectedText.ToString(), Is.EqualTo(Text));
    }

    [Test]
    public void Edit_ExtendToTheLastFromTheStart_SelectsEverythingOnToTheEnd()
    {
        _tree.Focus(_widget);
        _tree.Navigate(NavigationAction.MoveToTheFirst);

        _tree.Edit(EditAction.ExtendToTheLast, _clipboard);

        Assert.That(_field.Editable.SelectedText.ToString(), Is.EqualTo(Text));
    }

    [Test]
    public void Edit_ExtendRightFromTheStart_SelectsTheFirstCharacter()
    {
        _tree.Focus(_widget);
        _tree.Navigate(NavigationAction.MoveToTheFirst);

        _tree.Edit(EditAction.ExtendRight, _clipboard);

        Assert.That(_field.Editable.SelectedText.ToString(), Is.EqualTo("g"));
    }

    [Test]
    public void Edit_AWordStepRightFromTheStart_ReachesTheStartOfTheSecondWord()
    {
        _tree.Focus(_widget);
        _tree.Navigate(NavigationAction.MoveToTheFirst);

        _tree.Edit(EditAction.MoveWordRight, _clipboard);

        Assert.That(_field.Editable.Caret, Is.EqualTo("grain ".Length));
    }

    [Test]
    public void Edit_ExtendWordRightFromTheStart_SelectsTheFirstWord()
    {
        _tree.Focus(_widget);
        _tree.Navigate(NavigationAction.MoveToTheFirst);

        _tree.Edit(EditAction.ExtendWordRight, _clipboard);

        Assert.That(_field.Editable.SelectedText.ToString(), Is.EqualTo("grain "));
    }

    [Test]
    public void Edit_DeleteBack_TakesTheCharacterBeforeTheCaret()
    {
        _tree.Focus(_widget);

        _tree.Edit(EditAction.DeleteBack, _clipboard);

        Assert.That(_field.Editable.Text.ToString(), Is.EqualTo("grain depo"));
    }

    [Test]
    public void Edit_DeleteForwardFromTheStart_TakesTheCharacterAfterTheCaret()
    {
        _tree.Focus(_widget);
        _tree.Navigate(NavigationAction.MoveToTheFirst);

        _tree.Edit(EditAction.DeleteForward, _clipboard);

        Assert.That(_field.Editable.Text.ToString(), Is.EqualTo("rain depot"));
    }

    [Test]
    public void Edit_CopyThenPasteAtTheStart_PutsTheSelectionInAgain()
    {
        _tree.Focus(_widget);
        _tree.Edit(EditAction.SelectAll, _clipboard);

        _tree.Edit(EditAction.Copy, _clipboard);
        _tree.Navigate(NavigationAction.MoveToTheFirst);
        _tree.Edit(EditAction.Paste, _clipboard);

        Assert.Multiple(() =>
        {
            Assert.That(_clipboard.ReadText(), Is.EqualTo(Text));
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo(Text + Text));
        });
    }

    [Test]
    public void Edit_Cut_TakesTheSelectionOutAndPutsItOnTheClipboard()
    {
        _tree.Focus(_widget);
        _tree.Edit(EditAction.ExtendToTheFirst, _clipboard);

        _tree.Edit(EditAction.Cut, _clipboard);

        Assert.Multiple(() =>
        {
            Assert.That(_clipboard.ReadText(), Is.EqualTo(Text));
            Assert.That(_field.Editable.Text.ToString(), Is.Empty);
        });
    }

    [Test]
    public void Edit_AnyEditWhileAPressIsStillDraggingASelection_EndsTheDrag()
    {
        _tree.Focus(_widget);
        _field.StartSelecting(atMilliseconds: 0);

        _tree.Edit(EditAction.ExtendLeft, _clipboard);

        Assert.That(_field.IsSelecting, Is.False);
    }

    [Test]
    public void Edit_AValueNoEditingActionStandsFor_IsRefused()
    {
        _tree.Focus(_widget);

        Assert.Throws<ArgumentOutOfRangeException>(() => _tree.Edit((EditAction)99, _clipboard));
    }

    [Test]
    public void Edit_WithNoClipboard_IsRefused()
    {
        Assert.Throws<ArgumentNullException>(() => _tree.Edit(EditAction.Copy, null!));
    }

    [Test]
    public void Compose_WhatAnInputMethodHasSoFar_ShowsItInsideTheField()
    {
        _tree.Focus(_widget);

        var took = _tree.Compose("に", caret: -1);

        Assert.Multiple(() =>
        {
            Assert.That(took, Is.EqualTo(_widget));
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo(Text + "に"));
            Assert.That(_field.Editable.Composition.ToString(), Is.EqualTo("に"));
            Assert.That(_field.Editable.IsComposing, Is.True);
        });
    }

    // The method sends the whole of what it has each time, so the second event is not added to the first.
    [Test]
    public void Compose_ASecondTime_ReplacesWhatTheMethodLastComposed()
    {
        _tree.Focus(_widget);
        _tree.Compose("に", caret: -1);

        _tree.Compose("にほん", caret: -1);

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo(Text + "にほん"));
            Assert.That(_field.Editable.Composition.ToString(), Is.EqualTo("にほん"));
        });
    }

    [Test]
    public void Compose_WithACaretOfItsOwn_PutsTheFieldsCaretThatFarIntoTheComposition()
    {
        _tree.Focus(_widget);

        _tree.Compose("にほん", caret: 1);

        Assert.That(_field.Editable.Caret, Is.EqualTo(Text.Length + 1));
    }

    // The method counts its caret in characters, not in the UTF-16 units a field holds, so a composition of
    // characters that take two units each puts the caret two units along for the method's one character.
    [Test]
    public void Compose_WithACaretOverCharactersOfTwoUnitsEach_CountsThemAsTheMethodDoes()
    {
        _tree.Focus(_widget);

        _tree.Compose("😀😀😀", caret: 2);

        Assert.That(_field.Editable.Caret, Is.EqualTo(Text.Length + 4));
    }

    [Test]
    public void Compose_WithACaretPastTheWholeComposition_LeavesItAtTheEndOfWhatWentIn()
    {
        _tree.Focus(_widget);

        _tree.Compose("にほん", caret: 9);

        Assert.That(_field.Editable.Caret, Is.EqualTo(Text.Length + 3));
    }

    // What a method commits arrives as ordinary typed text, which replaces the composition it was showing.
    [Test]
    public void Type_WhileAMethodIsComposing_PutsTheCommittedTextInPlaceOfTheComposition()
    {
        _tree.Focus(_widget);
        _tree.Compose("にほん", caret: -1);

        _tree.Type("日本");

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo(Text + "日本"));
            Assert.That(_field.Editable.IsComposing, Is.False);
            Assert.That(_field.Editable.Composition.ToString(), Is.Empty);
        });
    }

    [Test]
    public void Compose_WithNothingAtAll_EndsTheCompositionAndLeavesNoneOfItBehind()
    {
        _tree.Focus(_widget);
        _tree.Compose("にほん", caret: -1);

        _tree.Compose("", caret: -1);

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo(Text));
            Assert.That(_field.Editable.IsComposing, Is.False);
        });
    }

    // Half of what a method had in hand is text nobody asked for, so leaving the field takes it back out.
    [Test]
    public void LayOut_AFieldThatLostTheKeyboardMidComposition_HoldsNoneOfTheHalfComposedText()
    {
        _tree.Focus(_widget);
        _tree.Compose("にほん", caret: -1);

        _tree.Focus(_button);
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo(Text));
            Assert.That(_field.Editable.IsComposing, Is.False);
        });
    }

    // A view may put a value in while a method is still composing (the two share the field, goal.md). The
    // composition sat in text the value replaced, so the commit lands on the end of the value and takes
    // nothing out of it (adversary round 1, finding 1).
    [Test]
    public void Type_AfterAViewShowedAValueMidComposition_PutsTheCommittedTextOnTheEndOfIt()
    {
        _tree.Focus(_widget);
        _tree.Compose("\u306b\u307b", caret: -1);

        _field.Editable.Show("12");
        var took = _tree.Type("\u65e5\u672c");

        Assert.Multiple(() =>
        {
            Assert.That(took, Is.EqualTo(_widget));
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo("12\u65e5\u672c"));
            Assert.That(_field.Editable.IsComposing, Is.False);
        });
    }

    [Test]
    public void LayOut_AfterAViewEmptiedTheFieldMidCompositionAndTheFocusLeft_LeavesTheFieldEmpty()
    {
        _tree.Focus(_widget);
        _tree.Compose("\u306b\u307b\u3093", caret: -1);

        _field.Editable.Show("");
        _tree.Focus(_button);
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.Text.ToString(), Is.Empty);
            Assert.That(_field.Editable.IsComposing, Is.False);
        });
    }

    [Test]
    public void Navigate_CancelMidComposition_LeavesTheFieldWithNoneOfTheHalfComposedText()
    {
        _tree.Focus(_widget);
        _tree.Compose("にほん", caret: -1);

        _tree.Navigate(NavigationAction.Cancel);

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo(Text));
            Assert.That(_tree.Focused, Is.EqualTo(WidgetTree.NoWidget));
        });
    }

    // An input method composes against the text as it stands, so an edit of the player's own ends it first
    // rather than deleting half of what the method is still holding.
    [Test]
    public void Edit_DeleteBackMidComposition_TakesTheCompositionOutAndThenEditsTheTextItself()
    {
        _tree.Focus(_widget);
        _tree.Compose("にほん", caret: -1);

        _tree.Edit(EditAction.DeleteBack, _clipboard);

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo("grain depo"));
            Assert.That(_field.Editable.IsComposing, Is.False);
        });
    }
}
