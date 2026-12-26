// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;
using Economicon.Core;
using Economicon.UI;

namespace TestMod.Presentation;

/// <summary>
/// The widget kind the mod registers of its own (design principle 3): it measures a <see cref="WarmthBar"/>,
/// draws its track, its fill and its number, and answers the pointer for it. The engine's own kinds go
/// through the same registry, so a screen part the engine can add but a mod cannot does not exist.
/// </summary>
public sealed class WarmthBarType : WidgetType
{
    /// <summary>The track and the fill: the quads a bar writes when it is warm at all.</summary>
    private const int Quads = 2;

    /// <summary>The field of the mod's own def type a bar reads, as its layout file writes it.</summary>
    private const string WarmestField = "warmest";

    /// <summary>What a modder is told the warmth is for, in front of whatever is wrong with it.</summary>
    private const string WhatTheWarmestIsFor = "A warmth bar is full at the warmth its 'warmest' asks.";

    /// <summary>A kind of the mod's own, under the mod's own namespace.</summary>
    public WarmthBarType()
        : base(Kind)
    {
    }

    /// <summary>The ID the mod's widget kind is registered under.</summary>
    public static NamespacedId Kind => new("testmod:warmth-bar");

    /// <summary>The ID the mod registers under, which is the mod's own namespace.</summary>
    public static NamespacedId Registrant => new("testmod:ui");

    /// <summary>
    /// The def type a layout file names in its <c>type</c> field for a widget of this kind, which is the
    /// record the mod declares for it (<see cref="WarmthBarDef"/>). A second ID beside <see cref="Kind"/>,
    /// because the two answer different questions: the def type says what fields the entry has and the kind
    /// says what code builds and draws it.
    /// </summary>
    public static NamespacedId WidgetDefType => new("testmod:warmth-bar-widget");

    /// <summary>
    /// The registry the mod's screens are built with: the engine's kinds, as any screen has them, and the
    /// mod's own beside them - the warmth bar the pointer warms, the order slip the keyboard writes on
    /// (<see cref="OrderSlipType"/>), and the spark that draws a line of the mod's own
    /// (<see cref="WarmthSparkType"/>).
    /// </summary>
    public static WidgetTypes RegisteredBesideTheEngineKinds()
    {
        var types = new WidgetTypes();
        types.Register(Registrant, new WarmthBarType());
        types.Register(Registrant, new OrderSlipType());
        types.Register(Registrant, new WarmthSparkType());
        return types;
    }

    /// <summary>
    /// Reports what this kind cannot use of the entry a layout file wrote for one of its bars: an entry
    /// written under a def type that carries no warmth to be full at, and a warmth no bar can be full at.
    /// Only the mod knows either, so the kind reports them and the load reports nothing of its own
    /// (goal.md of work/m5-layout-files, <i>Mistakes are caught at load</i>).
    /// </summary>
    protected override void ReportWhatItCannotUse(WrittenWidget written)
    {
        if (written.Written is not WarmthBarDef bar)
        {
            written.Report(
                WarmestField,
                ContentErrorKind.MissingField,
                $"{WhatTheWarmestIsFor} This widget is written as a def of another type, and the warmth a "
                    + $"bar is full at is a field of '{WidgetDefType}'.");
            return;
        }

        if (bar.Warmest <= 0)
        {
            written.Report(
                WarmestField,
                ContentErrorKind.FieldOutOfRange,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} It is written as 1 degree or warmer, and this one is {1}.",
                    WhatTheWarmestIsFor,
                    bar.Warmest));
        }
    }

    /// <summary>
    /// A bar reads nothing of the view model, so it is made with the rest of the screen on whatever thread
    /// builds it and costs the frame that shows the screen nothing.
    /// </summary>
    protected override bool StateReadsTheViewModel => false;

    /// <summary>
    /// The bar one widget of this kind keeps, built from the warmth its own def type wrote and from the font
    /// the screen opened with. Called only after a load that reported nothing, so the entry is one of the
    /// mod's own def type and its warmth is one a bar can be full at.
    /// </summary>
    protected override object? StateFrom(
        Economicon.UI.WidgetDef written, WidgetBinding binding, IFontFace face, int pixelSize) =>
        new WarmthBar(face, pixelSize, ((WarmthBarDef)written).Warmest);

    /// <summary>Lays the bar's number out inside the box the tree gave the bar.</summary>
    protected override int LayOut(WidgetTree tree, int widget, LaidOutRect clip)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var bar = tree.StateOf<WarmthBar>(widget);
        bar.DrawIn(tree.Face);
        bar.LayOut(tree.ContentBoxOf(widget).Width);
        return 1;
    }

    /// <summary>
    /// Adds the bar's text, so a switch to another look has its glyphs ready as it has those of the engine's
    /// own kinds.
    /// </summary>
    protected override void WriteShownText(WidgetTree tree, int widget, ShownText into)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(into);

        var bar = tree.StateOf<WarmthBar>(widget);
        into.Add(ShownText.NumberCharacters, bar.PixelSize, theStyleSizesIt: false);
    }

    /// <summary>
    /// Writes the bar: its track over the whole widget, the warm part of it over the left of that, and the
    /// number over them, each in a colour of the style the theme resolved for the mod's own type ID
    /// (<see cref="Kind"/>), and in the mod's own colours where the theme styles the type nothing. A theme or
    /// a data mod restyles a mod's kind the way it restyles the engine's.
    /// </summary>
    protected override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(list);

        var bar = tree.StateOf<WarmthBar>(widget);
        var glyphs = bar.Glyphs;
        ThrowIfThereIsNoRoom(list, glyphs.Length);

        var style = tree.StyleOf(widget);
        var box = tree.RectangleOf(widget);
        list.AddQuad(box, style.Surface ?? WarmthBar.Track);
        list.AddQuad(
            new LaidOutRect(box.X, box.Y, bar.FilledWidth(box.Width), box.Height),
            style.Accent ?? WarmthBar.Fill);
        if (glyphs.Length > 0)
        {
            list.AddGlyphRun(
                tree.ContentBoxOf(widget),
                bar.PixelSize,
                style.Foreground ?? NeutralLook.Text,
                glyphs);
        }
    }

    /// <summary>
    /// Reports the state a reader of the screen needs of a bar: how warm the cell is and how warm the mod
    /// counts as full, so an agent reading the mod's screen sees what the bar shows without the picture. A
    /// mod declares its fields through the engine's public API alone, and the engine names none of them.
    /// </summary>
    protected override void WriteState(WidgetTree tree, int widget, ReportedState state)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(state);

        var bar = tree.StateOf<WarmthBar>(widget);
        state.Write("warmth", bar.Warmth);
        state.Write("warmest", bar.Warmest);
    }

    /// <summary>A bar takes the pointer, so what is behind it on the mod's screen is not hovered through it.</summary>
    protected override bool TakesPointer(WidgetTree tree, int widget) => true;

    /// <summary>
    /// A click sets the bar's warmth to how far along the bar it landed, so the mod's own kind answers the
    /// pointer with a picture of its own the way the engine's kinds do. A click at the bar's left edge is no
    /// warmth at all and one at its right edge is its hottest.
    /// </summary>
    protected override void Clicked(WidgetTree tree, int widget, PointerFrame frame)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var box = tree.PixelRectangleOf(widget);
        tree.StateOf<WarmthBar>(widget).WarmTo(frame.XInPixels - box.X, box.Width);
    }

    /// <summary>Lays the number out again when the warmth the bar shows has moved.</summary>
    protected override bool StartLayout(WidgetTree tree, int widget)
    {
        ArgumentNullException.ThrowIfNull(tree);

        return tree.StateOf<WarmthBar>(widget).Stale;
    }

    protected override void MakeStale(WidgetTree tree, int widget)
    {
        ArgumentNullException.ThrowIfNull(tree);

        tree.StateOf<WarmthBar>(widget).MakeStale();
    }

    /// <summary>
    /// Refuses a draw list too small for the bar, naming what is left and what the bar needs. The engine's
    /// add methods do not check, so every kind checks for itself (UiDrawList.AddQuad).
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
                "The draw list has room for {0} quads, {1} glyph runs and {2} glyphs, and this warmth bar "
                + "needs {3} quads, 1 glyph run and {4} glyphs.",
                list.RoomForQuads,
                list.RoomForGlyphRuns,
                list.RoomForGlyphs,
                Quads,
                glyphs));
    }
}
