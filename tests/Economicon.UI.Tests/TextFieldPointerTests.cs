// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What the pointer and the keyboard do to a text field, with no window anywhere: a press puts the caret
/// where it landed, holding the button drags a selection out, the release ends it, a second press in time
/// selects the word under it, Escape leaves the field, and a field that loses the keyboard is no longer
/// selecting anything.
/// </summary>
/// <remarks>
/// Every glyph of the test face advances exactly one pixel size, so where a press lands in the text is a
/// number of characters and not a measurement: a press at <c>6 * Advance</c> is the boundary before the
/// seventh character.
/// </remarks>
[TestFixture]
internal sealed class TextFieldPointerTests
{
    private const int Screen = 200;
    private const int PixelSize = 4;
    private const int Advance = PixelSize;
    private const string Text = "grain depot";

    /// <summary>How far down the field every press in these tests lands, well inside its one line.</summary>
    private const int Down = 5;

    private static readonly WidgetLooks Looks = WidgetLooks.Neutral;

    private WidgetTree _tree = null!;
    private TextFieldWidget _field = null!;
    private int _widget;
    private int _button;

    [SetUp]
    public void BuildTheScreen()
    {
        _tree = new WidgetTree();
        var face = new FixedAdvanceFontFace();
        _field = new TextFieldWidget(face, PixelSize);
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
    public void ReportPointer_APressInTheMiddleOfTheText_PutsTheCaretWhereItLanded()
    {
        PressAt(6 * Advance);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.Focused, Is.EqualTo(_widget), "the press gave the field the keyboard");
            Assert.That(_field.Editable.Caret, Is.EqualTo("grain ".Length));
            Assert.That(_field.Editable.HasSelection, Is.False, "a press alone selects nothing");
            Assert.That(_field.IsSelecting, Is.True, "the button is still down");
        });
    }

    [Test]
    public void ReportPointer_APressInTheRightHalfOfACharacter_PutsTheCaretAfterThatCharacter()
    {
        PressAt((2 * Advance) + (Advance - 1));

        Assert.That(_field.Editable.Caret, Is.EqualTo(3));
    }

    [Test]
    public void ReportPointer_ThePointerDraggedWhileTheButtonIsDown_ExtendsTheSelectionToWhereItIs()
    {
        PressAt(0);

        DragTo(5 * Advance);

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.SelectedText.ToString(), Is.EqualTo("grain"));
            Assert.That(_field.Editable.Caret, Is.EqualTo("grain".Length));
            Assert.That(_field.IsSelecting, Is.True);
        });
    }

    [Test]
    public void ReportPointer_TheButtonComingUpAfterADrag_EndsTheDragAndKeepsTheSelection()
    {
        PressAt(0);
        DragTo(5 * Advance);

        ReleaseAt(5 * Advance);

        Assert.Multiple(() =>
        {
            Assert.That(_field.IsSelecting, Is.False, "the drag is over");
            Assert.That(_field.Editable.SelectedText.ToString(), Is.EqualTo("grain"), "what it selected");
        });
    }

    [Test]
    public void ReportPointer_ThePointerMovedAfterTheButtonCameUp_LeavesTheSelectionWhereTheDragEndedIt()
    {
        PressAt(0);
        DragTo(5 * Advance);
        ReleaseAt(5 * Advance);

        MoveTo(9 * Advance);

        Assert.That(_field.Editable.SelectedText.ToString(), Is.EqualTo("grain"));
    }

    [Test]
    public void ReportPointer_ASecondPressInsideTheDoubleClickTime_SelectsTheWordUnderIt()
    {
        ClickAt(8 * Advance);

        ClickAt(8 * Advance, Looks.TextField.DoubleClickMilliseconds);

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.SelectedText.ToString(), Is.EqualTo("depot"));
            Assert.That(_field.Editable.Caret, Is.EqualTo(Text.Length), "the caret is at the word's end");
        });
    }

    [Test]
    public void ReportPointer_ASecondPressAfterTheDoubleClickTime_PutsTheCaretThereAndSelectsNothing()
    {
        ClickAt(8 * Advance);

        ClickAt(8 * Advance, Looks.TextField.DoubleClickMilliseconds + 1);

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.HasSelection, Is.False);
            Assert.That(_field.Editable.Caret, Is.EqualTo(8));
        });
    }

    [Test]
    public void ReportPointer_ADoubleClickOnTheSpaceBetweenTwoWords_SelectsTheSpaceAndNeitherWord()
    {
        ClickAt((5 * Advance) + 1);

        ClickAt((5 * Advance) + 1, Looks.TextField.DoubleClickMilliseconds);

        Assert.That(_field.Editable.SelectedText.ToString(), Is.EqualTo(" "));
    }

    [Test]
    public void ReportPointer_APressPastTheEndOfTheText_PutsTheCaretAfterTheLastCharacter()
    {
        PressAt(Screen - 1);

        Assert.That(_field.Editable.Caret, Is.EqualTo(Text.Length));
    }

    [Test]
    public void Navigate_CancelWhileTheFieldHoldsTheKeyboard_LeavesTheFieldWithNothingFocused()
    {
        PressAt(6 * Advance);
        ReleaseAt(6 * Advance);

        var answered = _tree.Navigate(NavigationAction.Cancel);

        Assert.Multiple(() =>
        {
            Assert.That(answered, Is.EqualTo(_widget), "the field answered Escape");
            Assert.That(_tree.Focused, Is.EqualTo(WidgetTree.NoWidget), "nothing holds the keyboard");
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo(Text), "the text is left as it was");
        });
    }

    [Test]
    public void Navigate_CancelWhileAPressIsStillDraggingASelection_EndsTheDrag()
    {
        PressAt(0);
        DragTo(5 * Advance);

        _tree.Navigate(NavigationAction.Cancel);

        Assert.That(_field.IsSelecting, Is.False);
    }

    /// <summary>
    /// The focus can leave a field under the player's hands - the game disables it, or the screen chooses
    /// another tab - and the press that was dragging a selection out of it is then no selection at all. The
    /// next layout of the screen is what the field is told by, and a frame always lays out.
    /// </summary>
    [Test]
    public void LayOut_AFieldThatLostTheKeyboardWhileAPressWasDraggingASelection_EndsTheDrag()
    {
        PressAt(0);
        DragTo(5 * Advance);

        _tree.Focus(_button);
        _tree.LayOut(Screen, Screen);

        Assert.That(_field.IsSelecting, Is.False);
    }

    [Test]
    public void ReportPointer_ADragInAFieldThatLostTheKeyboardMidDrag_ExtendsNothingMore()
    {
        PressAt(0);
        DragTo(5 * Advance);
        _tree.Focus(_button);

        DragTo(9 * Advance);

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.SelectedText.ToString(), Is.EqualTo("grain"), "where the drag ended");
            Assert.That(_field.IsSelecting, Is.False);
        });
    }

    /// <summary>
    /// What the host tells its bindings: the whole keyboard is the interface's while a field holds it, and
    /// nobody's while a widget the keyboard only navigates holds it or while nothing does.
    /// </summary>
    [Test]
    public void KeyboardIsTaken_AFieldThenAButtonThenNothingFocused_IsTrueOnlyForTheField()
    {
        _tree.Focus(_widget);
        Assert.That(_tree.KeyboardIsTaken, Is.True, "a field is being typed in");

        _tree.Focus(_button);
        Assert.That(_tree.KeyboardIsTaken, Is.False, "a button only navigates");

        _tree.FocusNothing();
        Assert.That(_tree.KeyboardIsTaken, Is.False, "the game has every key");
    }

    [Test]
    public void KeyboardIsTaken_AFocusedFieldTheGameThenDisables_IsFalseAgain()
    {
        _tree.Focus(_widget);

        _field.Enabled = false;

        Assert.That(_tree.KeyboardIsTaken, Is.False, "a field that can no longer be typed in");
    }

    [Test]
    public void ReportPointer_APressOnADisabledField_LeavesTheKeyboardWhereItWas()
    {
        _field.Enabled = false;

        PressAt(6 * Advance);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.Focused, Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(_field.IsSelecting, Is.False);
        });
    }

    private void PressAt(int x, long atMilliseconds = 0) => Report(
        new PointerFrame(x, Down) { WentDown = true, IsDown = true, AtMilliseconds = atMilliseconds });

    private void DragTo(int x, long atMilliseconds = 0) =>
        Report(new PointerFrame(x, Down) { IsDown = true, AtMilliseconds = atMilliseconds });

    private void ReleaseAt(int x, long atMilliseconds = 0) =>
        Report(new PointerFrame(x, Down) { WentUp = true, AtMilliseconds = atMilliseconds });

    private void MoveTo(int x, long atMilliseconds = 0) =>
        Report(new PointerFrame(x, Down) { AtMilliseconds = atMilliseconds });

    // A whole click inside one frame, which is what a press and a release between two frames comes to.
    private void ClickAt(int x, long atMilliseconds = 0) => Report(
        new PointerFrame(x, Down) { WentDown = true, WentUp = true, AtMilliseconds = atMilliseconds });

    private void Report(PointerFrame frame)
    {
        _tree.ReportPointer(frame, Looks);
        _tree.LayOut(Screen, Screen);
    }
}
