// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Platform;
using Economicon.UI;

namespace TestMod.Presentation;

/// <summary>
/// The typed-in widget kind the mod registers of its own (design principle 3): it takes the focus, takes the
/// keyboard while it holds the focus, reads the text the system made of the player's keys, shows what an
/// input method is composing, moves its caret by the navigation actions a pack put on keys, and deletes and
/// pastes by the editing actions. Every one of them arrives through the same members of
/// <see cref="WidgetType"/> the engine's own field answers, so a widget the player can type into that the
/// engine can ship but a mod cannot does not exist (goal.md of m5-keyboard-text-entry, <c>Moddability</c>).
/// </summary>
public sealed class OrderSlipType : WidgetType
{
    /// <summary>The paper and the caret: the quads a slip writes while it holds the keyboard.</summary>
    private const int Quads = 2;

    /// <summary>How wide the caret is drawn, in logical units.</summary>
    private const int CaretThickness = 1;

    /// <summary>A kind of the mod's own, under the mod's own namespace.</summary>
    public OrderSlipType()
        : base(Kind)
    {
    }

    /// <summary>The ID the mod's typed-in widget kind is registered under.</summary>
    public static NamespacedId Kind => new("testmod:order-slip");

    /// <summary>Lays the order out inside the box the tree gave the slip.</summary>
    protected override int LayOut(WidgetTree tree, int widget, LaidOutRect clip)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var slip = tree.StateOf<OrderSlip>(widget);
        slip.DrawIn(tree.Face);
        slip.LayOut(tree.ContentBoxOf(widget).Width);
        return 1;
    }

    /// <summary>
    /// Adds the slip's text, so a switch to another look has its glyphs ready as it has those of the engine's
    /// own kinds.
    /// </summary>
    protected override void WriteShownText(WidgetTree tree, int widget, ShownText into)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(into);

        var slip = tree.StateOf<OrderSlip>(widget);
        into.Add(slip.Editable.Text, slip.PixelSize, theStyleSizesIt: false);
    }

    /// <summary>
    /// Writes the slip: its paper over the whole widget, the order in its style's text colour, and the caret
    /// where it stands while the slip holds the keyboard, so a mod's own kind is styled by a theme exactly as
    /// the engine's kinds are.
    /// </summary>
    protected override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(list);

        var slip = tree.StateOf<OrderSlip>(widget);
        var glyphs = slip.Glyphs;
        ThrowIfThereIsNoRoom(list, glyphs.Length);

        ref readonly var style = ref tree.StyleOf(widget);
        var box = tree.ContentBoxOf(widget);
        list.AddQuad(tree.RectangleOf(widget), style.Background ?? OrderSlip.Paper);
        if (glyphs.Length > 0)
        {
            list.AddGlyphRun(
                new LaidOutRect(
                    box.X - slip.Editable.ScrollInPixels, box.Y, slip.LaidOut.Width, box.Height),
                slip.PixelSize,
                style.Foreground ?? NeutralLook.Text,
                glyphs);
        }

        if (tree.IsFocused(widget))
        {
            var caret = slip.Editable.CaretInPixels(slip.Face, slip.PixelSize)
                - slip.Editable.ScrollInPixels;
            list.AddQuad(
                new LaidOutRect(
                    box.X + Math.Clamp(caret, 0, Math.Max(0, box.Width - CaretThickness)),
                    box.Y,
                    CaretThickness,
                    box.Height),
                style.Caret ?? NeutralLook.Caret);
        }
    }

    /// <summary>A slip takes the pointer, so what is behind it on the mod's screen is not hovered through it.</summary>
    protected override bool TakesPointer(WidgetTree tree, int widget) => true;

    /// <summary>A slip is written on, so Tab stops at it.</summary>
    protected override bool TakesFocus(WidgetTree tree, int widget) => true;

    /// <summary>While the slip holds the focus every key is its own: a letter is text to write, not a command.</summary>
    protected override bool TakesTheKeyboard(WidgetTree tree, int widget) => true;

    /// <summary>
    /// The plain arrows and Home and End move the caret along the one line, and Escape leaves the slip and
    /// gives the keyboard back to the screen behind it. The rest are nothing to one line of text.
    /// </summary>
    protected override bool Navigate(WidgetTree tree, int widget, NavigationAction action)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var editable = tree.StateOf<OrderSlip>(widget).Editable;
        switch (action)
        {
            case NavigationAction.Cancel:
                editable.AbandonTheComposition();
                tree.FocusNothing();
                return true;
            case NavigationAction.MoveLeft:
                return TheCaretMoves(editable, CaretStep.Left);
            case NavigationAction.MoveRight:
                return TheCaretMoves(editable, CaretStep.Right);
            case NavigationAction.MoveToTheFirst:
                return TheCaretMoves(editable, CaretStep.ToTheStart);
            case NavigationAction.MoveToTheLast:
                return TheCaretMoves(editable, CaretStep.ToTheEnd);
            default:
                return false;
        }
    }

    /// <summary>The text the system made of the keys goes in where the caret stands, over any composition.</summary>
    protected override bool Type(WidgetTree tree, int widget, ReadOnlySpan<char> text)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var editable = tree.StateOf<OrderSlip>(widget).Editable;
        editable.AbandonTheComposition();
        editable.Insert(text);
        return true;
    }

    /// <summary>What a method is composing is shown on the slip, as the characters it will become.</summary>
    protected override bool Compose(WidgetTree tree, int widget, ReadOnlySpan<char> text, int caret)
    {
        ArgumentNullException.ThrowIfNull(tree);

        tree.StateOf<OrderSlip>(widget).Editable.Compose(text, caret);
        return true;
    }

    /// <summary>
    /// Deleting, selecting all and the clipboard, whichever keys the player's bindings put them on. The
    /// selection steps are nothing to a slip, which is written on and never selected out of.
    /// </summary>
    protected override bool Edit(WidgetTree tree, int widget, EditAction action, Clipboard clipboard)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(clipboard);

        var editable = tree.StateOf<OrderSlip>(widget).Editable;
        editable.AbandonTheComposition();
        switch (action)
        {
            case EditAction.DeleteBack:
                editable.DeleteBack();
                return true;
            case EditAction.DeleteForward:
                editable.DeleteForward();
                return true;
            case EditAction.SelectAll:
                editable.SelectAll();
                return true;
            case EditAction.Copy:
                editable.Copy(clipboard);
                return true;
            case EditAction.Cut:
                editable.Cut(clipboard);
                return true;
            case EditAction.Paste:
                editable.Paste(clipboard);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Lays the order out again when the text behind it has moved.</summary>
    protected override bool StartLayout(WidgetTree tree, int widget)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var slip = tree.StateOf<OrderSlip>(widget);
        if (!tree.IsFocused(widget))
        {
            // Half of what an input method had in hand is not text anyone asked for, so a slip the player
            // has left gives it back.
            slip.Editable.AbandonTheComposition();
        }

        return slip.Stale(tree.ContentBoxOf(widget).Width);
    }

    protected override void MakeStale(WidgetTree tree, int widget)
    {
        ArgumentNullException.ThrowIfNull(tree);

        tree.StateOf<OrderSlip>(widget).MakeStale();
    }

    private static bool TheCaretMoves(EditableText editable, CaretStep step)
    {
        editable.Move(step, extendingTheSelection: false);
        return true;
    }

    /// <summary>
    /// Refuses a draw list too small for the slip, naming what is left and what it needs. The engine's add
    /// methods do not check, so every kind checks for itself (UiDrawList.AddQuad).
    /// </summary>
    private static void ThrowIfThereIsNoRoom(UiDrawList list, int glyphs)
    {
        if (list.RoomForQuads >= Quads && list.RoomForGlyphRuns >= 1 && list.RoomForGlyphs >= glyphs)
        {
            return;
        }

        throw new InvalidOperationException(
            string.Format(
                CultureInfo.InvariantCulture,
                "The draw list has room for {0} quads, {1} glyph runs and {2} glyphs, and this order slip "
                + "needs {3} quads, 1 glyph run and {4} glyphs.",
                list.RoomForQuads,
                list.RoomForGlyphRuns,
                list.RoomForGlyphs,
                Quads,
                glyphs));
    }
}
