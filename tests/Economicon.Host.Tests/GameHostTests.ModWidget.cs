// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;
using Economicon.UI.Tests;
using NUnit.Framework;
using TestMod.Presentation;

namespace Economicon.Host.Tests;

/// <summary>
/// A widget kind a mod registered, driven by the keyboard alone in a running host: the focus reaches it by
/// Tab, the text the system made of the keys lands on it, the navigation actions move its caret, the editing
/// actions delete and paste, and Escape gives the keyboard back. Nothing here touches the mouse and nothing
/// here names a key: every one of them arrives through the members of <c>WidgetType</c> the engine's own
/// field answers and the keys the engine's interface pack declares (goal.md, <i>Moddability</i>).
/// </summary>
public partial class GameHostTests
{
    /// <summary>How many characters the mod keeps room for on one slip.</summary>
    private const int SlipCharacters = 32;

    [Test]
    public void NextFrame_TabbingToAModsSlipAndTyping_WritesOnItAndMovesTheCaretInThatFramesPixels()
    {
        using var screen = AModsOrderSlip(out var slip);
        screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);
        screen.Settle();
        var before = screen.CaretColumn(DownTheField);

        screen.Type("ab");

        Assert.Multiple(() =>
        {
            Assert.That(screen.Tree.Focused, Is.EqualTo(screen.Widget), "the slip Tab stopped at");
            Assert.That(slip.Editable.Text.ToString(), Is.EqualTo("ab"), "what was written on the slip");
            Assert.That(before, Is.EqualTo(FieldInset), "the caret at the start of an empty slip");
            Assert.That(
                screen.CaretColumn(DownTheField),
                Is.EqualTo(FieldInset + (2 * FieldPixelSize)),
                "two characters further along");
            screen.AssertItRespondedInThePumpedFrame(withAPress: true);
        });
    }

    [Test]
    public void NextFrame_TheArrowAndDeleteKeysOnAModsSlip_MoveItsCaretAndTakeACharacterOff()
    {
        using var screen = AModsOrderSlip(out var slip);
        screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);
        screen.Type("abc");

        screen.PressTheKeyBoundTo(NavigationAction.MoveLeft);
        screen.PressTheKeyBoundTo(EditAction.DeleteBack);

        Assert.Multiple(() =>
        {
            Assert.That(slip.Editable.Text.ToString(), Is.EqualTo("ac"), "the character the caret stood after");
            Assert.That(slip.Editable.Caret, Is.EqualTo(1), "where the caret was left");
        });
    }

    [Test]
    public void NextFrame_APasteOnToAModsSlip_PutsTheClipboardsTextOnIt()
    {
        using var screen = AModsOrderSlip(out var slip);
        screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);
        screen.Clipboard.WriteText("oats");

        screen.PressTheKeyBoundTo(EditAction.Paste, WidgetScreen.TheShortcutKey);

        Assert.That(slip.Editable.Text.ToString(), Is.EqualTo("oats"));
    }

    [Test]
    public void NextFrame_EscapeOnAModsSlip_GivesTheKeyboardBackToTheScreen()
    {
        using var screen = AModsOrderSlip(out _);
        screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);

        screen.PressTheKeyBoundTo(NavigationAction.Cancel);

        Assert.Multiple(() =>
        {
            Assert.That(screen.Tree.Focused, Is.EqualTo(WidgetTree.NoWidget), "the widget holding the keyboard");
            Assert.That(screen.Tree.KeyboardIsTaken, Is.False, "whether a widget is being typed in");
        });
    }

    /// <summary>
    /// A screen whose first widget is the mod's own order slip, with one of the engine's buttons behind it so
    /// that moving the focus on really leaves the slip rather than wrapping round to it again. The slip is
    /// inset from its own box, as the engine's field is, so the caret at the start of the text is clear of the
    /// focus mark and a column of pixels says where the caret stands.
    /// </summary>
    private static WidgetScreen AModsOrderSlip(out OrderSlip slip)
    {
        var face = new FixedAdvanceFontFace();
        var written = new OrderSlip(face, FieldPixelSize, SlipCharacters);
        var screen = new WidgetScreen(tree =>
        {
            var widget = tree.Add(
                WidgetTree.Root,
                tree.KindFor(OrderSlipType.Kind),
                new WidgetLayout
                {
                    Width = WidgetScreen.Pixels,
                    Height = FieldHeight,
                    Padding = new Padding(FieldInset, FieldInset, FieldInset, FieldInset),
                },
                written,
                id: "order-slip");
            tree.Add(
                WidgetTree.Root,
                tree.KindFor(WidgetTree.Button),
                new WidgetLayout { Width = WidgetScreen.Pixels, Height = FieldHeight },
                new ButtonWidget("buy", face, FieldPixelSize),
                id: "button");
            return widget;
        });
        slip = written;
        return screen;
    }
}
