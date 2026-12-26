// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// One style a load's packs declared, read and checked: the slot it styles and the values it sets there,
/// each already a colour, a size or a choice rather than the text a def file wrote. A value the style leaves
/// out reads as nothing here, so resolving a widget's style can fall through to the theme it is built on
/// field by field.
/// </summary>
public sealed record PackStyle
{
    /// <summary>The style def's own <c>pack:name</c>, which is what a mod patches it by.</summary>
    public required NamespacedId Id { get; init; }

    /// <summary>The pack, file and line the style was written on: where a value of it came from.</summary>
    public required ContentLocation Where { get; init; }

    /// <summary>The theme it belongs to. The load has a theme of this ID.</summary>
    public required NamespacedId Theme { get; init; }

    /// <summary>The kind of widget it styles, under the ID that kind is registered by.</summary>
    public required NamespacedId Widget { get; init; }

    /// <summary>The style class it styles, or nothing when it is the plain style of the widget type.</summary>
    public string? StyleClass { get; init; }

    /// <summary>The fill behind the whole widget, premultiplied as every colour of the engine is.</summary>
    public Rgba? Background { get; init; }

    /// <summary>
    /// The fill a container paints across its whole box, premultiplied as every colour of the engine is, or
    /// nothing for a container that paints none.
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

    /// <summary>The colour the glyphs of a selected row, or of a field's selected text, are drawn in.</summary>
    public Rgba? SelectedForeground { get; init; }

    /// <summary>The fill of a widget holding a value that is refused.</summary>
    public Rgba? RefusedSurface { get; init; }

    /// <summary>The caret of a field, drawn only while the field holds the keyboard.</summary>
    public Rgba? Caret { get; init; }

    /// <summary>The lines a chart draws across its plot.</summary>
    public Rgba? Grid { get; init; }

    /// <summary>What marks the text an input method is still composing: the line drawn under it.</summary>
    public Rgba? Composition { get; init; }

    /// <summary>The font the widget's text is drawn in, by ID.</summary>
    public NamespacedId? Font { get; init; }

    /// <summary>The picture the widget draws as its icon, by ID.</summary>
    public NamespacedId? Icon { get; init; }

    /// <summary>The size the widget's glyphs are asked for, in logical pixels.</summary>
    public int? FontSize { get; init; }

    /// <summary>How tall the widget is, in logical pixels.</summary>
    public int? Height { get; init; }

    /// <summary>How thick a line the widget draws is, in logical pixels.</summary>
    public int? Thickness { get; init; }

    /// <summary>The space a container leaves between one child and the next, in logical pixels.</summary>
    public int? Gap { get; init; }

    /// <summary>
    /// How far one notch of the wheel moves what the widget holds, in logical pixels.
    /// </summary>
    public int? WheelStep { get; init; }

    /// <summary>
    /// A time the widget is driven by, in milliseconds of the clock a frame's pointer is timed by: a
    /// tooltip's wait, a field's double-click time.
    /// </summary>
    public int? Delay { get; init; }

    /// <summary>The space between the widget's own edges and its content.</summary>
    public Padding? Padding { get; init; }

    /// <summary>How a container places its children along the direction it lays out.</summary>
    public MainAlignment? MainAlignment { get; init; }

    /// <summary>How a container places its children across that direction.</summary>
    public CrossAlignment? CrossAlignment { get; init; }
}
