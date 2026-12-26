// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// What one widget is drawn with under a theme, with its style class already laid over its widget kind and
/// the theme it is built on already underneath: the answer a frame reads, by number, from
/// <see cref="ResolvedTheme.Style"/>. A field no style of the theme set reads as nothing, which is a
/// widget's own default to fill in.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ResolvedStyle
{
    /// <summary>The fill behind the whole widget, premultiplied as every colour of the engine is.</summary>
    public Rgba? Background { get; init; }

    /// <summary>
    /// The fill a container paints across its whole box, under its children and inside the clip of the
    /// scroll containers above it, or nothing for a container that paints none. Apart from
    /// <see cref="Background"/>, which a widget kind draws its own box over: a container has no kind, so
    /// naming this is how a pack asks the tree to paint one at all (<see cref="WidgetTree.WriteDrawList"/>).
    /// </summary>
    public Rgba? Backdrop { get; init; }

    /// <summary>The fill of a box drawn over that background.</summary>
    public Rgba? Surface { get; init; }

    /// <summary>The colour the widget's glyphs are drawn in.</summary>
    public Rgba? Foreground { get; init; }

    /// <summary>What a pressed or selected widget is drawn in.</summary>
    public Rgba? Accent { get; init; }

    /// <summary>
    /// The fill of the box while the pointer rests on the widget. A theme that sets a surface and leaves
    /// this out leaves the widget's own hovered default standing, which no theme's surface went into, so a
    /// theme is expected to set the two together.
    /// </summary>
    public Rgba? HoveredSurface { get; init; }

    /// <summary>The fill of the box of a widget that answers nothing.</summary>
    public Rgba? DisabledSurface { get; init; }

    /// <summary>The colour the glyphs of a widget that answers nothing are drawn in.</summary>
    public Rgba? DisabledForeground { get; init; }

    /// <summary>
    /// The colour the glyphs of a selected row, and of the text a field has selected, are drawn in, which
    /// is read against the <see cref="Accent"/> each of them is filled with. Nothing leaves both in the ink
    /// of every other row's text, which is what a theme written before this field said.
    /// </summary>
    public Rgba? SelectedForeground { get; init; }

    /// <summary>
    /// The fill of a widget holding a value that is refused, which is how a number field marks a number its
    /// range does not take (<see cref="NumberRefusal"/>).
    /// </summary>
    public Rgba? RefusedSurface { get; init; }

    /// <summary>The caret of a field, drawn only while the field holds the keyboard.</summary>
    public Rgba? Caret { get; init; }

    /// <summary>
    /// The lines a chart draws across its plot, one at each labelled tick of both its axes. A second ink
    /// beside the foreground, because a chart's labels and its grid are read apart from each other.
    /// </summary>
    public Rgba? Grid { get; init; }

    /// <summary>
    /// What marks the text an input method is still composing: the line drawn under it, so a player sees
    /// which characters are not typed yet.
    /// </summary>
    public Rgba? Composition { get; init; }

    /// <summary>The font the widget's text is drawn in, by ID.</summary>
    public NamespacedId? Font { get; init; }

    /// <summary>
    /// The picture the widget draws as its icon, by ID. The texture it is loaded into is
    /// <see cref="ThemeArt.IconOf"/>'s, looked up once per theme change.
    /// </summary>
    public NamespacedId? Icon { get; init; }

    /// <summary>The size the widget's glyphs are asked for, in logical pixels.</summary>
    public int? FontSize { get; init; }

    /// <summary>How tall the widget is, in logical pixels.</summary>
    public int? Height { get; init; }

    /// <summary>
    /// How thick a line the widget draws is, in logical pixels: a field's caret and the line under what is
    /// being composed, the mark round the widget holding the keyboard. Nothing draws no line at all.
    /// </summary>
    public int? Thickness { get; init; }

    /// <summary>The space a container leaves between one child and the next, in logical pixels.</summary>
    public int? Gap { get; init; }

    /// <summary>
    /// How far one notch of the wheel moves what the widget holds, in logical pixels.
    /// </summary>
    public int? WheelStep { get; init; }

    /// <summary>
    /// A time the widget is driven by, in milliseconds of the clock a frame's pointer is timed by: how long
    /// the pointer rests on a widget before its tooltip opens, and how close together two presses on a field
    /// are one double click.
    /// </summary>
    public int? Delay { get; init; }

    /// <summary>The space between the widget's own edges and its content.</summary>
    public Padding? Padding { get; init; }

    /// <summary>How a container places its children along the direction it lays out.</summary>
    public MainAlignment? MainAlignment { get; init; }

    /// <summary>How a container places its children across that direction.</summary>
    public CrossAlignment? CrossAlignment { get; init; }
}
