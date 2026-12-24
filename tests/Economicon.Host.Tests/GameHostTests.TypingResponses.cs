// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using Economicon.UI;
using Economicon.UI.Tests;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// Typing into a field in a running host drawing to a real device: the character the system made of the keys
/// and a move of the focus are both in the pixels of the first frame begun after the event, as every answer
/// to the pointer already was (goal.md, <i>Done when</i>, "Typing stays in the field, and shows at once").
/// An input method's composition, a paste and the keys of the engine's own pack go the same way.
/// </summary>
/// <remarks>
/// The glyph atlas is left empty, as it is for every next-frame test here, so a picture read back holds the
/// field's quads and no glyphs: what says the typing arrived is the caret, which stands one advance further
/// along for every character that went in, and which is the only thing in the picture drawn in its colour.
/// The pictures of a field with its text drawn are <c>TextFieldPictureTests</c>, in the interface's own tests.
/// </remarks>
public partial class GameHostTests
{
    /// <summary>The field's pixel size, which is also how far one character of the test face advances.</summary>
    private const int FieldPixelSize = 4;

    private const int FieldHeight = 10;

    /// <summary>
    /// How far the field's own text is inset from the box the focus mark is drawn round, so that the caret
    /// at the start of the text is clear of the mark and a column of pixels says where the caret stands.
    /// </summary>
    private const int FieldInset = 3;

    /// <summary>A row of pixels well inside the field's one line, which every caret test reads.</summary>
    private const int DownTheField = 5;

    /// <summary>More characters than the field's box holds, so the caret at its end scrolls the text off.</summary>
    private const string TextWiderThanTheField = "oat grain";

    [Test]
    public void NextFrame_ACharacterTypedIntoAField_ShowsTheCaretMovedOnInThatFramesPixels()
    {
        using var screen = AFieldWithTheKeyboard(out var field);
        screen.Settle();
        var before = screen.CaretColumn(DownTheField);

        screen.Type("a");

        Assert.Multiple(() =>
        {
            Assert.That(field.Editable.Text.ToString(), Is.EqualTo("a"), "the character the system sent");
            Assert.That(before, Is.EqualTo(FieldInset), "the caret at the start of an empty field");
            Assert.That(
                screen.CaretColumn(DownTheField),
                Is.EqualTo(FieldInset + FieldPixelSize),
                "one character further along");
            screen.AssertItRespondedInThePumpedFrame(withAPress: true);
        });
    }

    /// <summary>
    /// A frame that carries text alone is a frame the host counts as pumped, so the response to typing can
    /// be measured at all: physical keys say nothing about what was typed (goal.md, <i>Missing on main</i>).
    /// </summary>
    [Test]
    public void NextFrame_AFrameCarryingOnlyText_IsCountedAsAPumpedFrame()
    {
        using var screen = AFieldWithTheKeyboard(out _);
        screen.Settle();

        screen.Type("a");

        Assert.That(screen.PumpedFrameWasTheLastOne, Is.True);
    }

    [Test]
    public void NextFrame_TheFocusMovedOffAFieldByTab_TakesTheCaretOutOfThatFramesPixels()
    {
        using var screen = AFieldWithTheKeyboard(out _);
        screen.Settle();
        var before = screen.CaretColumn(DownTheField);

        screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.EqualTo(FieldInset), "the field held the keyboard");
            Assert.That(screen.CaretColumn(DownTheField), Is.EqualTo(-1), "and no longer does");
            screen.AssertItRespondedInThePumpedFrame(withAPress: true);
        });
    }

    [Test]
    public void NextFrame_AnInjectedComposition_ShowsWhatIsBeingComposedInThatFramesPixels()
    {
        using var screen = AFieldWithTheKeyboard(out var field);
        screen.Settle();

        screen.Compose("にほん");

        Assert.Multiple(() =>
        {
            Assert.That(field.Editable.Composition.ToString(), Is.EqualTo("にほん"));
            Assert.That(
                screen.CaretColumn(DownTheField),
                Is.EqualTo(FieldInset + (3 * FieldPixelSize)),
                "the caret stands after the three characters being composed");
            screen.AssertItRespondedInThePumpedFrame(withAPress: true);
        });
    }

    [Test]
    public void NextFrame_TheTextAMethodCommits_ReplacesTheCompositionItWasShowing()
    {
        using var screen = AFieldWithTheKeyboard(out var field);
        screen.Compose("にほん");

        screen.Type("日本");

        Assert.Multiple(() =>
        {
            Assert.That(field.Editable.Text.ToString(), Is.EqualTo("日本"));
            Assert.That(field.Editable.IsComposing, Is.False);
            Assert.That(screen.CaretColumn(DownTheField), Is.EqualTo(FieldInset + (2 * FieldPixelSize)));
        });
    }

    [Test]
    public void NextFrame_TheFocusLeavingAFieldMidComposition_LeavesNoHalfComposedTextInIt()
    {
        using var screen = AFieldWithTheKeyboard(out var field);
        screen.Compose("にほん");

        screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);

        Assert.Multiple(() =>
        {
            Assert.That(field.Editable.Text.ToString(), Is.Empty);
            Assert.That(field.Editable.IsComposing, Is.False);
            Assert.That(screen.CaretColumn(DownTheField), Is.EqualTo(-1), "and no caret of its own");
        });
    }

    [Test]
    public void NextFrame_APasteFromTheClipboard_PutsItInTheFieldInThatFramesPixels()
    {
        using var screen = AFieldWithTheKeyboard(out var field);
        screen.Clipboard.WriteText("oats");
        screen.Settle();

        screen.PressTheKeyBoundTo(EditAction.Paste, WidgetScreen.TheShortcutKey);

        Assert.Multiple(() =>
        {
            Assert.That(field.Editable.Text.ToString(), Is.EqualTo("oats"));
            Assert.That(
                screen.CaretColumn(DownTheField), Is.EqualTo(FieldInset + (4 * FieldPixelSize)));
            screen.AssertItRespondedInThePumpedFrame(withAPress: true);
        });
    }

    [Test]
    public void NextFrame_BackspaceInAFieldOfText_TakesACharacterOutInThatFramesPixels()
    {
        using var screen = AFieldWithTheKeyboard(out var field);
        screen.Type("oat");
        screen.Settle();

        screen.PressTheKeyBoundTo(EditAction.DeleteBack);

        Assert.Multiple(() =>
        {
            Assert.That(field.Editable.Text.ToString(), Is.EqualTo("oa"));
            Assert.That(screen.CaretColumn(DownTheField), Is.EqualTo(FieldInset + (2 * FieldPixelSize)));
            screen.AssertItRespondedInThePumpedFrame(withAPress: true);
        });
    }

    /// <summary>
    /// The key the pack binds to the first row or cell moves the caret to the start of a field's text, and
    /// text wider than the field scrolls back with it, so the caret the player moved is in the pixels of the
    /// frame that answers the key (adversary round 1, finding 2).
    /// </summary>
    [Test]
    public void NextFrame_TheKeyBoundToTheFirstCellInAFieldOfTextWiderThanIt_ShowsTheCaretBackAtItsStart()
    {
        using var screen = AFieldWithTheKeyboard(out var field);
        screen.Type(TextWiderThanTheField);
        screen.Settle();
        var scrolled = field.Editable.ScrollInPixels;

        screen.PressTheKeyBoundTo(NavigationAction.MoveToTheFirst);

        Assert.Multiple(() =>
        {
            Assert.That(scrolled, Is.GreaterThan(0), "the text was scrolled off while the caret was at its end");
            Assert.That(field.Editable.Caret, Is.Zero, "the key moved the caret to the start of the text");
            Assert.That(field.Editable.ScrollInPixels, Is.Zero, "the field scrolled back to the text's start");
            Assert.That(
                screen.CaretColumn(DownTheField),
                Is.EqualTo(FieldInset),
                "the caret is drawn at the start of the field");
            screen.AssertItRespondedInThePumpedFrame(withAPress: true);
        });
    }

    /// <summary>
    /// An offscreen host has no window, so there is nothing for text input to be started on: it reads as
    /// never started however long a field holds the keyboard, and asking for it fails nothing at all
    /// (goal.md, <i>Missing on main</i>, "The window is private to GameHost").
    /// </summary>
    [Test]
    public void NextFrame_AFieldHoldingTheKeyboardInAnOffscreenHost_StartsNoTextInputAndFailsNothing()
    {
        using var screen = AFieldWithTheKeyboard(out _);

        screen.Type("a");

        Assert.That(screen.TextInputStarted, Is.False);
    }

    /// <summary>
    /// Typing and moving the focus cost a warmed frame nothing in managed memory: the text, the glyphs it is
    /// laid out into and the keys the screen took are all buffers the field and the screen were built with.
    /// Copying and pasting are left out, which goal.md allows to allocate.
    /// </summary>
    [Test]
    public void NextFrame_TypingAndMovingTheFocusEveryFrame_AllocatesNothing()
    {
        using var screen = AFieldWithTheKeyboard(out var field);
        screen.Settle();

        Assert.That(Allocation.Measure(20, 200, screen.TypeAndMoveTheFocusOverAFrame), Is.Zero);
        Assert.That(field.Editable.Length, Is.Positive, "the frames really typed");
    }

    /// <summary>
    /// A screen of a field over a button, with the keyboard already in the field: a press puts the caret in,
    /// as a player's would. The field is inset from its own box so the caret at the start of the text is
    /// clear of the focus mark, and the button is there so that moving the focus on really leaves the field
    /// rather than wrapping round to it again.
    /// </summary>
    private static WidgetScreen AFieldWithTheKeyboard(out TextFieldWidget field)
    {
        var face = new FixedAdvanceFontFace();
        var built = new TextFieldWidget(face, FieldPixelSize);
        var screen = new WidgetScreen(tree =>
        {
            var widget = tree.Add(
                WidgetTree.Root,
                tree.KindFor(WidgetTree.TextField),
                new WidgetLayout
                {
                    Width = WidgetScreen.Pixels,
                    Height = FieldHeight,
                    Padding = new Padding(FieldInset, FieldInset, FieldInset, FieldInset),
                },
                built,
                id: "field");
            tree.Add(
                WidgetTree.Root,
                tree.KindFor(WidgetTree.Button),
                new WidgetLayout { Width = WidgetScreen.Pixels, Height = FieldHeight },
                new ButtonWidget("buy", face, FieldPixelSize),
                id: "button");
            return widget;
        });
        try
        {
            screen.ClickAt(FieldInset, DownTheField);
            Assert.That(screen.Tree.Focused, Is.EqualTo(screen.Widget), "the field holds the keyboard");
            field = built;
            return screen;
        }
        catch
        {
            screen.Dispose();
            throw;
        }
    }
}
