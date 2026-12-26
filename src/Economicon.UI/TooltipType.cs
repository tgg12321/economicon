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

    protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
    {
        var tooltip = tree.StateOf<TooltipWidget>(widget);
        ref readonly var style = ref tree.StyleOf(widget);
        if (!tooltip.IsOpen(tree, style.Delay ?? NeutralLook.TooltipDelay))
        {
            return;
        }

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

    protected internal override bool BelongsToAnotherWidget => true;

    protected internal override void BelongsTo(WidgetTree tree, int widget, int another)
    {
        ArgumentNullException.ThrowIfNull(tree);
        tree.StateOf<TooltipWidget>(widget).Owner = tree.HandleOf(another);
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
