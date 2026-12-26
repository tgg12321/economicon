// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// The <c>engine:checkbox</c> kind: a square box at the left of the widget, a mark inside it while the
/// checkbox is on, and the label in whatever the box and the gap of its style leave. A click turns it; a
/// disabled one takes no pointer, so it is drawn neither hovered nor turned by the pointer.
/// </summary>
internal sealed class CheckboxType() : WidgetType(WidgetTree.Checkbox)
{
    /// <summary>
    /// How much of the box's width the mark inside it takes, as a divisor of the border left on each side: a
    /// quarter of the box on each side leaves the mark half the box, which reads at every size the engine
    /// draws a checkbox at.
    /// </summary>
    private const int BorderAroundTheTick = 4;

    // The label wraps at the whole content width and the box and the gap are taken off it in the draw, as a
    // button's padding is.
    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip)
    {
        var checkbox = tree.StateOf<CheckboxWidget>(widget);
        checkbox.Label.DrawAt(tree.StyleOf(widget).FontSize, tree.Face);
        checkbox.Label.LayOut(tree.ContentBoxOf(widget).Width);
        return 1;
    }

    protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
    {
        var checkbox = tree.StateOf<CheckboxWidget>(widget);
        var glyphs = checkbox.Label.LaidOut.GlyphCount;
        var quads = checkbox.Checked ? 2 : 1;
        if (list.RoomForQuads < quads)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The draw list has room for {0} more quads, and this checkbox needs {1}.",
                    list.RoomForQuads,
                    quads),
                nameof(list));
        }

        if (glyphs > 0)
        {
            TextType.ThrowIfThereIsNoRoom(list, glyphs);
        }

        ref readonly var style = ref tree.StyleOf(widget);
        var box = BoxOf(tree, widget, style);
        list.AddQuad(box, BoxFillOf(tree, widget, checkbox, style));
        if (checkbox.Checked)
        {
            list.AddQuad(
                TickInside(box),
                checkbox.Enabled
                    ? style.Accent ?? NeutralLook.Tick
                    : style.DisabledForeground ?? NeutralLook.DisabledText);
        }

        if (glyphs > 0)
        {
            list.AddGlyphRun(
                LabelBoxOf(tree, widget, style),
                checkbox.Label.PixelSize,
                checkbox.Enabled
                    ? style.Foreground ?? NeutralLook.Text
                    : style.DisabledForeground ?? NeutralLook.DisabledText,
                checkbox.Label.Glyphs);
        }
    }

    protected internal override WidgetFields FieldsItReads => WidgetFields.Text | WidgetFields.Says;

    protected internal override BoundKind? ShowsBoundValue => BoundKind.Truth;

    protected internal override bool StateReadsTheViewModel => false;

    protected internal override object? StateFrom(
        WidgetDef written, WidgetBinding binding, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(written);
        return new CheckboxWidget(written.Text ?? "", face, pixelSize) { Enabled = written.TurnedOff is not { Truth: true } };
    }

    protected internal override bool CanBeTurnedOff => true;

    protected internal override void Bind(WidgetTree tree, int widget, WidgetBinding binding)
    {
        ArgumentNullException.ThrowIfNull(tree);
        var box = tree.StateOf<CheckboxWidget>(widget);
        binding.Shows(box);
        binding.Says(box.Label);
    }

    protected internal override void WriteShownText(WidgetTree tree, int widget, ShownText into) =>
        tree.StateOf<CheckboxWidget>(widget).Label.WriteShownText(into, theStyleSizesIt: true);

    protected internal override ReadOnlySpan<char> TextOf(WidgetTree tree, int widget) =>
        tree.StateOf<CheckboxWidget>(widget).Label.Text;

    protected internal override bool IsEnabled(WidgetTree tree, int widget) =>
        tree.StateOf<CheckboxWidget>(widget).Enabled;

    /// <summary>
    /// Reports whether the box is on, and the property it shows when a view model bound one. The label is
    /// already what the widget says.
    /// </summary>
    protected internal override void WriteState(WidgetTree tree, int widget, ReportedState state)
    {
        var checkbox = tree.StateOf<CheckboxWidget>(widget);
        state.Write("checked", checkbox.Checked);
        if (checkbox.BoundTo is { } property)
        {
            state.Write("bound", property);
        }
    }

    protected internal override bool TakesPointer(WidgetTree tree, int widget) =>
        tree.StateOf<CheckboxWidget>(widget).Enabled;

    protected internal override bool BlocksPointer(WidgetTree tree, int widget) => true;

    protected internal override bool TakesFocus(WidgetTree tree, int widget) =>
        tree.StateOf<CheckboxWidget>(widget).Enabled;

    protected internal override void Clicked(WidgetTree tree, int widget, PointerFrame frame) =>
        Toggle(tree, widget);

    protected internal override bool Navigate(WidgetTree tree, int widget, NavigationAction action)
    {
        if (action != NavigationAction.Activate)
        {
            return false;
        }

        Toggle(tree, widget);
        return true;
    }

    private static void Toggle(WidgetTree tree, int widget)
    {
        var checkbox = tree.StateOf<CheckboxWidget>(widget);
        checkbox.Checked = !checkbox.Checked;
    }

    protected internal override bool StartLayout(WidgetTree tree, int widget) =>
        tree.StateOf<CheckboxWidget>(widget).Label.Stale;

    protected internal override void MakeStale(WidgetTree tree, int widget) =>
        tree.StateOf<CheckboxWidget>(widget).Label.MakeStale();

    private static Rgba BoxFillOf(
        WidgetTree tree, int widget, CheckboxWidget checkbox, in ResolvedStyle style)
    {
        if (!checkbox.Enabled)
        {
            return style.DisabledSurface ?? NeutralLook.DisabledSurface;
        }

        return tree.IsHovered(widget)
            ? style.HoveredSurface ?? NeutralLook.HoveredSurface
            : style.Surface ?? NeutralLook.Surface;
    }

    /// <summary>The box itself, at the left of the widget's content and as tall as its style makes it.</summary>
    private static LaidOutRect BoxOf(WidgetTree tree, int widget, in ResolvedStyle style)
    {
        var content = tree.ContentBoxOf(widget);
        var asked = style.Height ?? NeutralLook.CheckboxSize;
        var size = Math.Min(asked, Math.Min(content.Width, content.Height));
        return new LaidOutRect(content.X, content.Y, size, size);
    }

    private static LaidOutRect TickInside(LaidOutRect box)
    {
        var border = box.Width / BorderAroundTheTick;
        return new LaidOutRect(
            box.X + border, box.Y + border, box.Width - (2 * border), box.Height - (2 * border));
    }

    /// <summary>What the box and the gap after it leave of the widget's content for the label.</summary>
    private static LaidOutRect LabelBoxOf(WidgetTree tree, int widget, in ResolvedStyle style)
    {
        var content = tree.ContentBoxOf(widget);
        var taken = BoxOf(tree, widget, style).Width + (style.Gap ?? NeutralLook.CheckboxGap);
        return new LaidOutRect(
            content.X + taken, content.Y, Math.Max(0, content.Width - taken), content.Height);
    }
}
