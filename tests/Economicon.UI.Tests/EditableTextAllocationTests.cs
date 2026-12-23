// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What editing a field costs on the frame path. A player types and holds arrows while the frame runs, so
/// nothing an edit, a caret step or the scroll that follows one does may touch the heap: the field's one
/// buffer is allocated when it is built and that is the only allocation there is. Copy and paste are left
/// out, because the clipboard is text and goal.md allows those to allocate.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class EditableTextAllocationTests
{
    private const int PixelSize = 8;
    private const int FieldWidth = 16 * PixelSize;
    private const int WarmUpEdits = 64;
    private const int MeasuredEdits = 1_024;

    /// <summary>A character outside the basic plane and one with a combining mark, which cost the most.</summary>
    private const string TheHardestText = "e\u0301\U0001F600 one two";

    private EditableText _field = null!;
    private FixedAdvanceFontFace _face = null!;

    [SetUp]
    public void BuildTheField()
    {
        _field = new EditableText(EditableText.MostCharactersAFieldHolds);
        _face = new FixedAdvanceFontFace();
    }

    [Test]
    public void Insert_TypingACharacterAndTakingItBackOverAndOver_AllocatesNothing()
    {
        _field.Insert("a name a player typed");

        var allocated = Allocation.Measure(WarmUpEdits, MeasuredEdits, _ => TypeAndTakeItBack());

        Assert.That(allocated, Is.Zero);
    }

    /// <summary>
    /// An input method sends the whole of what it has composed on every keystroke, so a composition is as
    /// much a per-frame path as typing is: each one takes the last out of the field and puts the new one in.
    /// </summary>
    [Test]
    public void Compose_AnInputMethodsCompositionGrowingAndCommitting_AllocatesNothing()
    {
        _field.Insert("a name a player typed");

        var allocated = Allocation.Measure(WarmUpEdits, MeasuredEdits, _ => ComposeAndCommit());

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void Move_EveryCaretStepOverTextWithMarksAndACharacterOutsideTheBasicPlane_AllocatesNothing()
    {
        _field.Insert(TheHardestText);

        var allocated = Allocation.Measure(WarmUpEdits, MeasuredEdits, _ => EveryStep());

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void ScrollToShowTheCaret_FollowingTheCaretAcrossTextWiderThanTheField_AllocatesNothing()
    {
        _field.Insert(new string('w', EditableText.MostCharactersAFieldHolds));

        var allocated = Allocation.Measure(WarmUpEdits, MeasuredEdits, _ => WalkAndScroll());

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void SelectAll_AndDeletingWhatWasSelectedOverAndOver_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpEdits, MeasuredEdits, _ => SelectEverythingAndRetype());

        Assert.That(allocated, Is.Zero);
    }

    private void TypeAndTakeItBack()
    {
        _field.Insert("x");
        _field.DeleteBack();
    }

    // One composition growing a character at a time and then committed, which is what an input method sends
    // over the frames a player spends on one word.
    private void ComposeAndCommit()
    {
        _field.Compose("に", 1);
        _field.Compose("にほ", 2);
        _field.Compose("にほん", 3);
        _field.AbandonTheComposition();
        _field.Insert("日本");
        _field.DeleteBack();
        _field.DeleteBack();
    }

    private void EveryStep()
    {
        _field.Move(CaretStep.ToTheStart, extendingTheSelection: false);
        _field.Move(CaretStep.Right, extendingTheSelection: false);
        _field.Move(CaretStep.Right, extendingTheSelection: true);
        _field.Move(CaretStep.WordRight, extendingTheSelection: false);
        _field.Move(CaretStep.ToTheEnd, extendingTheSelection: false);
        _field.Move(CaretStep.Left, extendingTheSelection: false);
        _field.Move(CaretStep.WordLeft, extendingTheSelection: true);
    }

    private void WalkAndScroll()
    {
        _field.Move(CaretStep.ToTheEnd, extendingTheSelection: false);
        _field.ScrollToShowTheCaret(_face, PixelSize, FieldWidth);
        _field.Move(CaretStep.ToTheStart, extendingTheSelection: false);
        _field.ScrollToShowTheCaret(_face, PixelSize, FieldWidth);
    }

    private void SelectEverythingAndRetype()
    {
        _field.SelectAll();
        _field.Insert("a name a player typed");
    }
}
