// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// The <c>engine:button</c> kind: a face in the colour its style gives what the pointer is doing to it, with
/// its label inside that style's padding. A disabled button takes no pointer, so it is drawn neither hovered
/// nor pressed however the pointer sits.
/// </summary>
internal sealed class ButtonType() : WidgetType(WidgetTree.Button)
{
    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip)
    {
        var button = tree.StateOf<ButtonWidget>(widget);
        button.Label.DrawAt(tree.StyleOf(widget).FontSize);
        button.Label.LayOut(tree.ContentBoxOf(widget).Width);
        return 1;
    }

    protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
    {
        var button = tree.StateOf<ButtonWidget>(widget);
        var glyphs = button.Label.LaidOut.GlyphCount;
        if (list.RoomForQuads < 1)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The draw list has room for {0} more quads, and this button needs 1.",
                    list.RoomForQuads),
                nameof(list));
        }

        if (glyphs > 0)
        {
            TextType.ThrowIfThereIsNoRoom(list, glyphs);
        }

        ref readonly var style = ref tree.StyleOf(widget);
        list.AddQuad(tree.RectangleOf(widget), FaceOf(tree, widget, button, style));
        if (glyphs > 0)
        {
            list.AddGlyphRun(
                LabelBoxOf(tree, widget, style),
                button.Label.PixelSize,
                button.Enabled
                    ? style.Foreground ?? NeutralLook.Text
                    : style.DisabledForeground ?? NeutralLook.DisabledText,
                button.Label.Glyphs);
        }
    }

    protected internal override bool GivesACommand => true;

    protected internal override bool OpensAScreen => true;

    protected internal override NamespacedId? ScreenItOpens(WidgetTree tree, int widget)
    {
        ArgumentNullException.ThrowIfNull(tree);
        return tree.StateOf<ButtonWidget>(widget).Opens;
    }

    protected internal override bool CanBeTurnedOff => true;

    protected internal override object? StateFrom(
        WidgetDef written, WidgetBinding binding, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(written);
        return new ButtonWidget(written.Text ?? "", face, pixelSize)
        {
            Enabled = written.TurnedOff is not { Truth: true },
            Opens = written.Opens is null ? null : new NamespacedId(written.Opens),
        };
    }

    protected internal override void Bind(WidgetTree tree, int widget, WidgetBinding binding)
    {
        ArgumentNullException.ThrowIfNull(tree);
        binding.Gives(tree, widget);
        binding.Says(tree.StateOf<ButtonWidget>(widget).Label);
    }

    protected internal override ReadOnlySpan<char> TextOf(WidgetTree tree, int widget) =>
        tree.StateOf<ButtonWidget>(widget).Label.Text;

    protected internal override bool IsEnabled(WidgetTree tree, int widget) =>
        tree.StateOf<ButtonWidget>(widget).Enabled;

    /// <summary>
    /// Reports whether the button is being pressed right now, and the command a click on it gives when a
    /// view model bound one. The label is already what the widget says, so it is not reported twice.
    /// </summary>
    protected internal override void WriteState(WidgetTree tree, int widget, ReportedState state)
    {
        state.Write("pressed", tree.IsPressed(widget));
        if (tree.StateOf<ButtonWidget>(widget).Submits is { } command)
        {
            state.Write("command", command);
        }

        // Where a press would take the player: an agent reads a screen as a tree and has no other way to see
        // it (.claude/rules/visibility.md).
        if (tree.StateOf<ButtonWidget>(widget).Opens is { } screen)
        {
            state.Write("opens", screen.ToString());
        }
    }

    protected internal override bool TakesPointer(WidgetTree tree, int widget) =>
        tree.StateOf<ButtonWidget>(widget).Enabled;

    protected internal override bool BlocksPointer(WidgetTree tree, int widget) => true;

    protected internal override bool TakesFocus(WidgetTree tree, int widget) =>
        tree.StateOf<ButtonWidget>(widget).Enabled;

    // A button is pressed and that is all: the press is the answer itself, as a click's is, so there is no
    // state to move and the widget the call answers is what tells a host the button went.
    protected internal override bool Navigate(WidgetTree tree, int widget, NavigationAction action) =>
        action == NavigationAction.Activate;

    protected internal override bool StartLayout(WidgetTree tree, int widget) =>
        tree.StateOf<ButtonWidget>(widget).Label.Stale;

    protected internal override void MakeStale(WidgetTree tree, int widget) =>
        tree.StateOf<ButtonWidget>(widget).Label.MakeStale();

    private static Rgba FaceOf(WidgetTree tree, int widget, ButtonWidget button, in ResolvedStyle style)
    {
        if (!button.Enabled)
        {
            return style.DisabledSurface ?? NeutralLook.DisabledSurface;
        }

        if (tree.IsPressed(widget))
        {
            return style.Accent ?? NeutralLook.PressedSurface;
        }

        return tree.IsHovered(widget)
            ? style.HoveredSurface ?? NeutralLook.HoveredSurface
            : style.Surface ?? NeutralLook.Surface;
    }

    private static LaidOutRect LabelBoxOf(WidgetTree tree, int widget, in ResolvedStyle style)
    {
        var box = tree.ContentBoxOf(widget);
        var padding = style.Padding ?? NeutralLook.ButtonPadding;
        return new LaidOutRect(
            box.X + padding.Left,
            box.Y + padding.Top,
            Math.Max(0, box.Width - padding.Left - padding.Right),
            Math.Max(0, box.Height - padding.Top - padding.Bottom));
    }
}
