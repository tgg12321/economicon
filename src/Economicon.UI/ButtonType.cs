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
        ref readonly var style = ref tree.StyleOf(widget);
        button.Label.DrawAt(style.FontSize, tree.Face);

        // Wrapped in the room it is drawn in and not in the whole content box: a label laid out in the box
        // and drawn inside the padding keeps every word on one line and runs over the button's own edge.
        button.Label.LayOut(LabelBoxOf(tree, widget, style).Width);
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

    protected internal override WidgetFields FieldsItReads => WidgetFields.Text | WidgetFields.Says;

    protected internal override bool GivesACommand => true;

    protected internal override bool StateReadsTheViewModel => false;

    protected internal override bool CanBeTurnedOff => true;

    protected internal override object? StateFrom(
        WidgetDef written, WidgetBinding binding, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(written);
        return new ButtonWidget(written.Text ?? "", face, pixelSize)
        {
            Enabled = written.TurnedOff is not { Truth: true },

            // A load that reported nothing is behind this, so a screen named here is one a pack declares.
            Opens = written.Opens is { } screen ? new NamespacedId(screen) : null,
        };
    }

    protected internal override bool OpensAScreen => true;

    protected internal override NamespacedId? ScreenOpenedBy(WidgetTree tree, int widget) =>
        tree.StateOf<ButtonWidget>(widget).Opens;

    protected internal override void Bind(WidgetTree tree, int widget, WidgetBinding binding)
    {
        ArgumentNullException.ThrowIfNull(tree);
        binding.Gives(tree, widget);
        binding.Says(tree.StateOf<ButtonWidget>(widget).Label);
    }

    protected internal override void WriteShownText(WidgetTree tree, int widget, ShownText into) =>
        tree.StateOf<ButtonWidget>(widget).Label.WriteShownText(into, theStyleSizesIt: true);

    protected internal override ReadOnlySpan<char> TextOf(WidgetTree tree, int widget) =>
        tree.StateOf<ButtonWidget>(widget).Label.Text;

    protected internal override bool IsEnabled(WidgetTree tree, int widget) =>
        tree.StateOf<ButtonWidget>(widget).Enabled;

    /// <summary>
    /// Reports whether the button is being pressed right now, whether its whole label is drawn inside it,
    /// and the command a click on it gives when a view model bound one. The label is already what the widget
    /// says, so it is not reported twice.
    /// </summary>
    protected internal override void WriteState(WidgetTree tree, int widget, ReportedState state)
    {
        var button = tree.StateOf<ButtonWidget>(widget);
        state.Write("pressed", tree.IsPressed(widget));
        state.Write("labelFits", TheWholeLabelIsDrawnInside(tree, widget, button));
        if (button.Submits is { } command)
        {
            state.Write("command", command);
        }

        if (button.Opens is { } screen)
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

    /// <summary>
    /// Whether the label the last layout came to is drawn wholly inside the room the button gives it. A
    /// label a button cannot hold is the one thing about a button a reader of the screen cannot work out
    /// for itself: it would have to lay the text out in the font the screen is drawn in to know how wide it
    /// is (work/idle-game-polish/goal.md, <i>Readable at a glance</i>).
    /// </summary>
    private static bool TheWholeLabelIsDrawnInside(WidgetTree tree, int widget, ButtonWidget button)
    {
        var room = LabelBoxOf(tree, widget, tree.StyleOf(widget));
        var laidOut = button.Label.LaidOut;
        return laidOut.Width <= room.Width && laidOut.Height <= room.Height;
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
