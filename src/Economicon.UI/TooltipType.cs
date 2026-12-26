// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.UI;

/// <summary>
/// The <c>engine:tooltip</c> kind: a note drawn over everything else in the frame once the pointer has rested
/// on the widget the tooltip belongs to for the delay its style sets, in the colours that style gives it. It
/// takes no pointer of its own, so it never stands between the pointer and whatever it is over.
/// </summary>
internal sealed class TooltipType() : WidgetType(WidgetTree.Tooltip)
{
    // The fields a fault about the note points at, as a layout file writes them.
    private const string TextField = "text";

    private const string BelongsToField = "belongsTo";

    private const string WidestLineField = "widestLine";

    private const string PaddingField = "padding";

    protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip)
    {
        var tooltip = tree.StateOf<TooltipWidget>(widget);
        tooltip.Text.DrawAt(pixelSize: null, tree.Face);
        tooltip.LayOut(tree.RectangleOf(WidgetTree.Root), tooltip.OwnerBoxIn(tree));
        return 1;
    }

    /// <summary>
    /// Reports the box the note is really drawn in. A tooltip is laid out against the screen and the widget
    /// it is about rather than by the container holding it, so the rectangle the tree keeps for it is not
    /// where it stands: without this an agent could read that a note is shown but never where, nor how big
    /// the padding of its layout file made it.
    /// </summary>
    protected internal override void WriteState(WidgetTree tree, int widget, ReportedState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var box = tree.StateOf<TooltipWidget>(widget).Box;
        state.Write("x", box.X);
        state.Write("y", box.Y);
        state.Write("width", box.Width);
        state.Write("height", box.Height);
    }

    protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
    {
        if (!ShownNow(tree, widget))
        {
            return;
        }

        var tooltip = tree.StateOf<TooltipWidget>(widget);
        ref readonly var style = ref tree.StyleOf(widget);
        var glyphs = tooltip.Text.LaidOut.GlyphCount;
        if (list.RoomForQuads < 1)
        {
            throw new ArgumentException(
                "The draw list has room for no more quads, and this tooltip needs one.", nameof(list));
        }

        if (glyphs > 0)
        {
            TextType.ThrowIfThereIsNoRoom(list, glyphs);
        }

        list.AddQuad(tooltip.Box, style.Background ?? NeutralLook.TooltipBackground);
        if (glyphs > 0)
        {
            list.AddGlyphRun(
                tooltip.TextBox(),
                tooltip.Text.PixelSize,
                style.Foreground ?? NeutralLook.Text,
                tooltip.Text.Glyphs);
        }
    }

    protected internal override void WriteShownText(WidgetTree tree, int widget, ShownText into) =>
        tree.StateOf<TooltipWidget>(widget).Text.WriteShownText(into, theStyleSizesIt: false);

    protected internal override ReadOnlySpan<char> TextOf(WidgetTree tree, int widget) =>
        tree.StateOf<TooltipWidget>(widget).Text.Text;

    // A tooltip is a note about another widget: the pointer belongs to that widget, not to the note over it.
    protected internal override bool TakesPointer(WidgetTree tree, int widget) => false;

    /// <summary>
    /// A tooltip is on the screen only while it is open, so an agent reading the screen as a tree reads a
    /// closed one as a widget the screen is not showing rather than as a note that is on it.
    /// </summary>
    protected internal override bool ShownNow(WidgetTree tree, int widget)
    {
        ArgumentNullException.ThrowIfNull(tree);
        return tree.StateOf<TooltipWidget>(widget)
            .IsOpen(tree, tree.StyleOf(widget).Delay ?? NeutralLook.TooltipDelay);
    }

    protected internal override bool BelongsToAnotherWidget => true;

    // Both ways round: the note learns which widget it opens over, and that widget learns it has a note. A
    // chart fills its own note with the reading under the pointer, so a chart told of none answers the
    // pointer with nothing at all, however the file wrote the note beside it.
    protected internal override void BelongsTo(WidgetTree tree, int widget, int another)
    {
        ArgumentNullException.ThrowIfNull(tree);
        var note = tree.StateOf<TooltipWidget>(widget);
        note.Owner = tree.HandleOf(another);
        tree.Types.TypeOf(tree.KindOf(another))?.Noted(tree, another, note);
    }

    protected internal override WidgetFields FieldsItReads =>
        WidgetFields.Text | WidgetFields.WidestLine | WidgetFields.Padding;

    protected internal override void ReportWhatItCannotUse(WrittenWidget written)
    {
        var note = written.Written;
        if (note.Text is null)
        {
            written.Report(
                TextField,
                ContentErrorKind.MissingField,
                "A tooltip is a note about another widget, so it is written with the note it says.");
        }

        if (note.BelongsTo is null)
        {
            written.Report(
                BelongsToField,
                ContentErrorKind.MissingField,
                "A tooltip opens while the pointer rests on the widget it is about, so it is written with "
                    + $"the '{BelongsToField}' of that widget. One about none never opens.");
        }

        written.ReportASizeItCannotUse(
            WidestLineField,
            note.WidestLine,
            1,
            "A tooltip is as wide as its longest line and no wider, so it is written with how far a line of "
                + "its note may run.");
        ReportThePaddingItCannotUse(written, note.Padding);
    }

    protected internal override bool StateReadsTheViewModel => false;

    protected internal override object StateFrom(
        WidgetDef written, WidgetBinding binding, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(written);
        return new TooltipWidget(
            written.Text!, face, pixelSize, (int)written.WidestLine!.Pixels, PaddingOf(written.Padding));
    }

    private static Padding PaddingOf(PaddingDef? padding) =>
        padding is null
            ? default
            : new Padding(
                (int)padding.Left, (int)padding.Top, (int)padding.Right, (int)padding.Bottom);

    // Each side on its own, so a file with two sides wrong hears about both of them in one run.
    private static void ReportThePaddingItCannotUse(WrittenWidget written, PaddingDef? padding)
    {
        if (padding is null)
        {
            return;
        }

        ReportASideItCannotUse(written, "left", padding.Left);
        ReportASideItCannotUse(written, "top", padding.Top);
        ReportASideItCannotUse(written, "right", padding.Right);
        ReportASideItCannotUse(written, "bottom", padding.Bottom);
    }

    private static void ReportASideItCannotUse(WrittenWidget written, string side, long pixels) =>
        written.ReportASizeItCannotUse(
            $"{PaddingField}.{side}",
            new PixelsDef { Pixels = pixels },
            0,
            $"A tooltip keeps its note this far inside its own {side} edge.");

    protected internal override bool DrawnOverEverything => true;

    protected internal override bool StartLayout(WidgetTree tree, int widget) =>
        tree.StateOf<TooltipWidget>(widget).MustLayOutAgain(tree);

    protected internal override void MakeStale(WidgetTree tree, int widget) =>
        tree.StateOf<TooltipWidget>(widget).Text.MakeStale();
}
