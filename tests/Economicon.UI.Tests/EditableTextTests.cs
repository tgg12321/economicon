// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The text a field holds and what the keyboard does to it: where the caret stands, what is selected, and
/// what typing, deleting and the steps leave behind. No window and no widget: this is the model the text
/// field is built on.
/// </summary>
internal sealed class EditableTextTests
{
    /// <summary>A combining acute, which belongs to the character before it.</summary>
    private const string CombiningAcute = "\u0301";

    /// <summary>A character outside the basic plane, which is two UTF-16 units.</summary>
    private const string OutsideTheBasicPlane = "\U0001F600";

    [Test]
    public void Text_OfANewField_IsEmptyWithTheCaretAtTheStart()
    {
        var field = new EditableText(16);

        Assert.Multiple(() =>
        {
            Assert.That(field.Text.ToString(), Is.Empty);
            Assert.That(field.Length, Is.Zero);
            Assert.That(field.Caret, Is.Zero);
            Assert.That(field.HasSelection, Is.False);
            Assert.That(field.MostCharacters, Is.EqualTo(16));
        });
    }

    [Test]
    public void New_AFieldLongerThanAFieldMayBe_IsRefused()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                () => new EditableText(EditableText.MostCharactersAFieldHolds + 1),
                Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => new EditableText(0), Throws.TypeOf<ArgumentOutOfRangeException>());
        });
    }

    [Test]
    public void Insert_TypingIntoAnEmptyField_PutsTheTextInAndLeavesTheCaretAfterIt()
    {
        var field = new EditableText(16);

        var refused = field.Insert("abc");

        Assert.Multiple(() =>
        {
            Assert.That(field.Text.ToString(), Is.EqualTo("abc"));
            Assert.That(field.Caret, Is.EqualTo(3));
            Assert.That(refused, Is.Zero);
        });
    }

    [Test]
    public void Insert_TypingWhereTheCaretStands_PutsTheTextThere()
    {
        var field = new EditableText(16);
        field.Insert("ac");
        field.Move(CaretStep.Left, extendingTheSelection: false);

        field.Insert("b");

        Assert.Multiple(() =>
        {
            Assert.That(field.Text.ToString(), Is.EqualTo("abc"));
            Assert.That(field.Caret, Is.EqualTo(2));
        });
    }

    [Test]
    public void Insert_MoreThanTheFieldHolds_KeepsWhatFitsAndRefusesTheRest()
    {
        var field = new EditableText(4);

        var refused = field.Insert("abcdef");

        Assert.Multiple(() =>
        {
            Assert.That(field.Text.ToString(), Is.EqualTo("abcd"));
            Assert.That(refused, Is.EqualTo(2));
            Assert.That(field.Caret, Is.EqualTo(4));
        });
    }

    [Test]
    public void Insert_TheWholeOfWhatAFieldHoldsAndOneMore_StopsAtTwoHundredAndFiftySix()
    {
        var field = new EditableText(EditableText.MostCharactersAFieldHolds);

        var refused = field.Insert(new string('a', EditableText.MostCharactersAFieldHolds + 1));

        Assert.Multiple(() =>
        {
            Assert.That(field.Length, Is.EqualTo(256));
            Assert.That(field.MostCharacters, Is.EqualTo(256));
            Assert.That(refused, Is.EqualTo(1));
        });
    }

    [Test]
    public void Insert_IntoAFullFieldWithOneUnitLeftAndACharacterOfTwoUnits_TakesNeitherHalf()
    {
        var field = new EditableText(4);
        field.Insert("abc");

        // One unit is left and the character needs two: half a character is not a character, so none of it
        // goes in rather than a lone surrogate.
        var refused = field.Insert(OutsideTheBasicPlane);

        Assert.Multiple(() =>
        {
            Assert.That(field.Text.ToString(), Is.EqualTo("abc"));
            Assert.That(refused, Is.EqualTo(2));
        });
    }

    [Test]
    public void Insert_TheFieldsOwnText_IsRefused()
    {
        var field = new EditableText(16);
        field.Insert("abc");

        // The shift that makes room would move the very characters it was about to read, so the field
        // refuses rather than scrambling its own text.
        Assert.That(() => field.Insert(field.Text), Throws.TypeOf<ArgumentException>());
    }

    [Test]
    public void Insert_OverASelection_ReplacesIt()
    {
        var field = new EditableText(16);
        field.Insert("abcd");
        field.Move(CaretStep.ToTheStart, extendingTheSelection: false);
        field.Move(CaretStep.Right, extendingTheSelection: true);
        field.Move(CaretStep.Right, extendingTheSelection: true);

        field.Insert("X");

        Assert.Multiple(() =>
        {
            Assert.That(field.Text.ToString(), Is.EqualTo("Xcd"));
            Assert.That(field.Caret, Is.EqualTo(1));
            Assert.That(field.HasSelection, Is.False);
        });
    }

    [Test]
    public void Insert_ALineBreakInTheTextPasted_PutsNoSecondLineInTheField()
    {
        var field = new EditableText(32);

        field.Insert("one\r\ntwo\nthree\rfour");

        // A field that shows one line sanitizes line breaks out, as a single-line text input does; the text
        // around them stays, so nothing the person pasted is lost but the breaks.
        Assert.That(field.Text.ToString(), Is.EqualTo("onetwothreefour"));
    }

    [Test]
    public void Move_RightOverACharacterOutsideTheBasicPlane_StepsOverBothOfItsUnits()
    {
        var field = new EditableText(16);
        field.Insert(OutsideTheBasicPlane + "a");
        field.Move(CaretStep.ToTheStart, extendingTheSelection: false);

        field.Move(CaretStep.Right, extendingTheSelection: false);

        Assert.That(field.Caret, Is.EqualTo(2));
    }

    [Test]
    public void Move_LeftOverACharacterOutsideTheBasicPlane_StepsOverBothOfItsUnits()
    {
        var field = new EditableText(16);
        field.Insert(OutsideTheBasicPlane);

        field.Move(CaretStep.Left, extendingTheSelection: false);

        Assert.That(field.Caret, Is.Zero);
    }

    [Test]
    public void Move_RightOverACharacterWithACombiningMark_StepsOverTheMarkToo()
    {
        var field = new EditableText(16);
        field.Insert("e" + CombiningAcute + "a");
        field.Move(CaretStep.ToTheStart, extendingTheSelection: false);

        field.Move(CaretStep.Right, extendingTheSelection: false);

        Assert.That(field.Caret, Is.EqualTo(2));
    }

    [Test]
    public void Move_LeftOverACharacterWithTwoCombiningMarks_StepsOverAllThree()
    {
        var field = new EditableText(16);
        field.Insert("e" + CombiningAcute + "\u0308");

        field.Move(CaretStep.Left, extendingTheSelection: false);

        Assert.That(field.Caret, Is.Zero);
    }

    [Test]
    public void Move_RightAtTheEndOfTheText_StaysThere()
    {
        var field = new EditableText(16);
        field.Insert("ab");

        field.Move(CaretStep.Right, extendingTheSelection: false);

        Assert.That(field.Caret, Is.EqualTo(2));
    }

    [Test]
    public void Move_LeftAtTheStart_StaysThere()
    {
        var field = new EditableText(16);
        field.Insert("ab");
        field.Move(CaretStep.ToTheStart, extendingTheSelection: false);

        field.Move(CaretStep.Left, extendingTheSelection: false);

        Assert.That(field.Caret, Is.Zero);
    }

    [Test]
    public void Move_ToTheEndAndToTheStart_ReachesEachEnd()
    {
        var field = new EditableText(16);
        field.Insert("abc");

        field.Move(CaretStep.ToTheStart, extendingTheSelection: false);
        var atTheStart = field.Caret;
        field.Move(CaretStep.ToTheEnd, extendingTheSelection: false);

        Assert.Multiple(() =>
        {
            Assert.That(atTheStart, Is.Zero);
            Assert.That(field.Caret, Is.EqualTo(3));
        });
    }

    [TestCase("one two three", 0, 4, Description = "to the start of the next word")]
    [TestCase("one two three", 4, 8, Description = "on from a word start")]
    [TestCase("one two three", 2, 4, Description = "out of the middle of a word")]
    [TestCase("one  two", 0, 5, Description = "over a run of spaces")]
    [TestCase("one", 0, 3, Description = "to the end where no word follows")]
    [TestCase("one.two", 0, 3, Description = "letters and punctuation are different words")]
    [TestCase("one.two", 3, 4, Description = "and the punctuation is a word of its own")]
    public void Move_WordRight_ReachesTheStartOfTheNextWord(string text, int from, int expected)
    {
        var field = FieldHolding(text, from);

        field.Move(CaretStep.WordRight, extendingTheSelection: false);

        Assert.That(field.Caret, Is.EqualTo(expected));
    }

    [TestCase("one two three", 13, 8, Description = "to the start of the word it is in")]
    [TestCase("one two three", 8, 4, Description = "on back from a word start")]
    [TestCase("one two three", 10, 8, Description = "out of the middle of a word")]
    [TestCase("one  two", 5, 0, Description = "back over a run of spaces")]
    [TestCase("one", 1, 0, Description = "to the start where no word precedes")]
    [TestCase("one.two", 7, 4, Description = "letters and punctuation are different words")]
    [TestCase("one.two", 4, 3, Description = "and the punctuation is a word of its own")]
    public void Move_WordLeft_ReachesTheStartOfTheWordBefore(string text, int from, int expected)
    {
        var field = FieldHolding(text, from);

        field.Move(CaretStep.WordLeft, extendingTheSelection: false);

        Assert.That(field.Caret, Is.EqualTo(expected));
    }

    [Test]
    public void Move_AWordStepOverACharacterWithACombiningMark_NeverLandsBetweenTheTwo()
    {
        // A combining mark is punctuation to the character classes and a word step walks whole characters,
        // so the mark goes with the letter it belongs to rather than counting as a word boundary.
        var field = FieldHolding("e" + CombiningAcute + " b", 0);

        field.Move(CaretStep.WordRight, extendingTheSelection: false);

        Assert.That(field.Caret, Is.EqualTo(3));
    }

    [Test]
    public void Move_ExtendingTheSelectionThenNot_KeepsTheAnchorThenDropsIt()
    {
        var field = FieldHolding("abcd", 1);

        field.Move(CaretStep.Right, extendingTheSelection: true);
        field.Move(CaretStep.Right, extendingTheSelection: true);
        var selected = field.SelectedText.ToString();
        field.Move(CaretStep.Right, extendingTheSelection: false);

        Assert.Multiple(() =>
        {
            Assert.That(selected, Is.EqualTo("bc"));
            Assert.That(field.HasSelection, Is.False);
            Assert.That(field.SelectedText.ToString(), Is.Empty);
        });
    }

    [Test]
    public void Move_WithoutExtendingWhileSomethingIsSelected_CollapsesToThatEndOfIt()
    {
        var field = FieldHolding("abcd", 1);
        field.Move(CaretStep.Right, extendingTheSelection: true);
        field.Move(CaretStep.Right, extendingTheSelection: true);

        // Left out of a selection goes to its left end rather than one further left, as every field does.
        field.Move(CaretStep.Left, extendingTheSelection: false);

        Assert.Multiple(() =>
        {
            Assert.That(field.Caret, Is.EqualTo(1));
            Assert.That(field.HasSelection, Is.False);
        });
    }

    [Test]
    public void Move_ExtendingBackOverTheAnchor_SelectsTheOtherWayRound()
    {
        var field = FieldHolding("abcd", 2);

        field.Move(CaretStep.Left, extendingTheSelection: true);
        field.Move(CaretStep.Left, extendingTheSelection: true);

        Assert.Multiple(() =>
        {
            Assert.That(field.Caret, Is.Zero);
            Assert.That(field.SelectedText.ToString(), Is.EqualTo("ab"));
        });
    }

    [Test]
    public void SelectAll_OnAFieldWithText_SelectsEverythingAndLeavesTheCaretAtTheEnd()
    {
        var field = FieldHolding("abc", 1);

        field.SelectAll();

        Assert.Multiple(() =>
        {
            Assert.That(field.SelectedText.ToString(), Is.EqualTo("abc"));
            Assert.That(field.Caret, Is.EqualTo(3));
        });
    }

    [Test]
    public void DeleteBack_WithNothingSelected_TakesTheCharacterBeforeTheCaret()
    {
        var field = FieldHolding("abc", 2);

        field.DeleteBack();

        Assert.Multiple(() =>
        {
            Assert.That(field.Text.ToString(), Is.EqualTo("ac"));
            Assert.That(field.Caret, Is.EqualTo(1));
        });
    }

    [TestCase("a\U0001F600", Description = "a character outside the basic plane")]
    [TestCase("ae\u0301", Description = "a character and its combining mark")]
    public void DeleteBack_OverACharacterOfSeveralUnits_TakesTheWholeCharacter(string text)
    {
        var field = FieldHolding(text, text.Length);

        field.DeleteBack();

        Assert.Multiple(() =>
        {
            Assert.That(field.Text.ToString(), Is.EqualTo("a"));
            Assert.That(field.Caret, Is.EqualTo(1));
        });
    }

    [Test]
    public void DeleteForward_WithNothingSelected_TakesTheCharacterAfterTheCaret()
    {
        var field = FieldHolding("abc", 1);

        field.DeleteForward();

        Assert.Multiple(() =>
        {
            Assert.That(field.Text.ToString(), Is.EqualTo("ac"));
            Assert.That(field.Caret, Is.EqualTo(1));
        });
    }

    [Test]
    public void DeleteForward_OverACharacterOutsideTheBasicPlane_TakesBothOfItsUnits()
    {
        var field = FieldHolding(OutsideTheBasicPlane + "a", 0);

        field.DeleteForward();

        Assert.That(field.Text.ToString(), Is.EqualTo("a"));
    }

    [Test]
    public void DeleteBack_WithSomethingSelected_TakesTheSelectionAndNothingMore()
    {
        var field = FieldHolding("abcd", 1);
        field.Move(CaretStep.Right, extendingTheSelection: true);
        field.Move(CaretStep.Right, extendingTheSelection: true);

        field.DeleteBack();

        Assert.Multiple(() =>
        {
            Assert.That(field.Text.ToString(), Is.EqualTo("ad"));
            Assert.That(field.Caret, Is.EqualTo(1));
        });
    }

    [Test]
    public void DeleteBack_AtTheStartOfTheText_ChangesNothing()
    {
        var field = FieldHolding("ab", 0);

        field.DeleteBack();

        Assert.That(field.Text.ToString(), Is.EqualTo("ab"));
    }

    [Test]
    public void DeleteForward_AtTheEndOfTheText_ChangesNothing()
    {
        var field = FieldHolding("ab", 2);

        field.DeleteForward();

        Assert.That(field.Text.ToString(), Is.EqualTo("ab"));
    }

    // A view putting a value in while a method is composing leaves the composition pointing at text that is
    // gone, so the next abandon - the commit, an edit, or the focus leaving - took out a run of the new value
    // or threw (adversary round 1, finding 1).
    [Test]
    public void Show_AValueWhileAMethodIsComposing_LeavesNoCompositionForTheNextAbandonToTakeOut()
    {
        var field = FieldHolding("grain", caret: 5);
        field.Compose("\u306b\u307b\u3093", caret: -1);

        field.Show("warehouse yard");
        field.AbandonTheComposition();
        field.Insert("!");

        Assert.Multiple(() =>
        {
            Assert.That(field.Text.ToString(), Is.EqualTo("warehouse yard!"));
            Assert.That(field.IsComposing, Is.False);
        });
    }

    /// <summary>A field holding <paramref name="text"/> with its caret at <paramref name="caret"/>.</summary>
    internal static EditableText FieldHolding(string text, int caret)
    {
        var field = new EditableText(EditableText.MostCharactersAFieldHolds);
        field.Insert(text);
        field.Move(CaretStep.ToTheStart, extendingTheSelection: false);
        while (field.Caret < caret && field.Caret < field.Length)
        {
            field.Move(CaretStep.Right, extendingTheSelection: false);
        }

        return field;
    }
}
