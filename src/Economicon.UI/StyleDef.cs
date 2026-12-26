// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One style as a pack writes it: which widgets of which theme it styles, and the values it sets on them.
/// It is the engine's own def type, loaded through the content loader's def registry under
/// <see cref="ThemeLibrary.StyleDefType"/>, so a game's theme and a mod restyling it both arrive by adding,
/// patching, replacing or removing one of these (design section 10).
/// </summary>
/// <remarks>
/// Every value but the theme and the widget type may be left out, and a style class sets only the fields it
/// names: a widget's style is resolved field by field from the theme, the widget type and the class over it
/// (<see cref="ThemeLibrary"/>). A size is a record of one number rather than a number, because a def file
/// has no optional number (<see cref="PixelsDef"/>).
/// </remarks>
public sealed record StyleDef
{
    /// <summary>
    /// The <c>pack:name</c> of the theme this style belongs to, which a theme def of the load declares.
    /// Styles name their theme rather than the theme listing them, so a mod adds one style to a theme
    /// without replacing the rest.
    /// </summary>
    public required string Theme { get; init; }

    /// <summary>
    /// The <c>pack:name</c> of the kind of widget this styles, under the ID that kind is registered by -
    /// <c>engine:table</c>, or a mod's own widget type. Text rather than a reference, because a widget type
    /// is registered in code and is no def for the loader to resolve a reference to.
    /// </summary>
    public required string Widget { get; init; }

    /// <summary>
    /// The style class this styles, over the plain style of the widget type, or nothing when it is the
    /// plain style of that type itself. A class is a name a game or a mod picks, such as <c>header</c>.
    /// </summary>
    public string? StyleClass { get; init; }

    /// <summary>The fill behind the whole widget, written as <c>#rrggbb</c> or <c>#rrggbbaa</c>.</summary>
    public string? Background { get; init; }

    /// <summary>
    /// The fill a container paints across its whole box, written as <c>#rrggbb</c> or <c>#rrggbbaa</c>, or
    /// nothing for a container that paints none. A row, a column or a scroll view has no widget kind of its
    /// own to draw a <see cref="Background"/> with, so naming this is how a pack asks for one to be painted
    /// at all; a theme that names none leaves every container drawing nothing, as they always did.
    /// </summary>
    public string? Backdrop { get; init; }

    /// <summary>The fill of a box drawn over that background, such as a table's cell.</summary>
    public string? Surface { get; init; }

    /// <summary>The colour the widget's glyphs are drawn in.</summary>
    public string? Foreground { get; init; }

    /// <summary>The one colour that stands out: what a pressed or selected widget is drawn in.</summary>
    public string? Accent { get; init; }

    /// <summary>The fill of the box while the pointer rests on the widget.</summary>
    public string? HoveredSurface { get; init; }

    /// <summary>The fill of the box of a widget that answers nothing.</summary>
    public string? DisabledSurface { get; init; }

    /// <summary>The colour the glyphs of a widget that answers nothing are drawn in.</summary>
    public string? DisabledForeground { get; init; }

    /// <summary>
    /// The colour the glyphs of a selected row, and of the text a field has selected, are drawn in, over
    /// the <see cref="Accent"/> each is filled with. A theme that names none leaves both in the ink of every
    /// other row's text.
    /// </summary>
    public string? SelectedForeground { get; init; }

    /// <summary>
    /// The fill of a widget holding a value that is refused, which is how a number field marks a number its
    /// range does not take.
    /// </summary>
    public string? RefusedSurface { get; init; }

    /// <summary>The caret of a field, drawn only while the field holds the keyboard.</summary>
    public string? Caret { get; init; }

    /// <summary>The lines a chart draws across its plot, one at each labelled tick of both its axes.</summary>
    public string? Grid { get; init; }

    /// <summary>
    /// What marks the text an input method is still composing: the line drawn under it.
    /// </summary>
    public string? Composition { get; init; }

    /// <summary>The <c>pack:name</c> of the font the widget's text is drawn in.</summary>
    public string? Font { get; init; }

    /// <summary>
    /// The <c>pack:name</c> of the picture the widget draws as its icon, which the pack holds at the path
    /// the texture loader derives from that ID. Text rather than a reference, for the reason
    /// <see cref="Font"/> is.
    /// </summary>
    public string? Icon { get; init; }

    /// <summary>The size the widget's glyphs are asked for, in logical pixels.</summary>
    public PixelsDef? FontSize { get; init; }

    /// <summary>How tall the widget is, in logical pixels: a table's row, a control's box.</summary>
    public PixelsDef? Height { get; init; }

    /// <summary>
    /// How thick a line the widget draws is, in logical pixels: a field's caret and the line under what is
    /// being composed, the mark round the widget holding the keyboard. A thickness of zero draws no line.
    /// </summary>
    public PixelsDef? Thickness { get; init; }

    /// <summary>The space a container leaves between one child and the next, in logical pixels.</summary>
    public PixelsDef? Gap { get; init; }

    /// <summary>
    /// How far one notch of the wheel moves what the widget holds, in logical pixels.
    /// </summary>
    public PixelsDef? WheelStep { get; init; }

    /// <summary>
    /// A time the widget is driven by, in milliseconds of the clock a frame's pointer is timed by: how long
    /// the pointer rests on a widget before its tooltip opens, and how close together two presses on a field
    /// are one double click.
    /// </summary>
    public MillisecondsDef? Delay { get; init; }

    /// <summary>The space between the widget's own edges and its content.</summary>
    public PaddingDef? Padding { get; init; }

    /// <summary>
    /// How a container places its children along the direction it lays out, written as the name of one of
    /// <see cref="UI.MainAlignment"/>'s values in lower case: <c>start</c>, <c>centre</c> or <c>end</c>.
    /// </summary>
    public string? MainAlignment { get; init; }

    /// <summary>
    /// How a container places its children across that direction, written as the name of one of
    /// <see cref="UI.CrossAlignment"/>'s values in lower case: <c>stretch</c>, <c>start</c>, <c>centre</c>
    /// or <c>end</c>.
    /// </summary>
    public string? CrossAlignment { get; init; }
}
