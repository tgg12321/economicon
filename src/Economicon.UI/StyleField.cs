// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One field of a style, which is what a resolved style is asked the source of
/// (<see cref="ResolvedTheme.SourceOf"/>). The set is the engine's, not a pack's: a widget reads these
/// fields in code, so a mod adds a style rather than a field.
/// </summary>
public enum StyleField
{
    /// <summary>The fill behind the whole widget.</summary>
    Background,

    /// <summary>The fill of a box drawn over that background.</summary>
    Surface,

    /// <summary>The colour the widget's glyphs are drawn in.</summary>
    Foreground,

    /// <summary>What a pressed or selected widget is drawn in.</summary>
    Accent,

    /// <summary>The font the widget's text is drawn in.</summary>
    Font,

    /// <summary>The size the widget's glyphs are asked for.</summary>
    FontSize,

    /// <summary>How tall the widget is.</summary>
    Height,

    /// <summary>The space a container leaves between one child and the next.</summary>
    Gap,

    /// <summary>The space between the widget's own edges and its content.</summary>
    Padding,

    /// <summary>How a container places its children along the direction it lays out.</summary>
    MainAlignment,

    /// <summary>How a container places its children across that direction.</summary>
    CrossAlignment,

    // Added after the fields above and numbered after them, so a field that was here before keeps the
    // number it had.

    /// <summary>The picture the widget draws as its icon.</summary>
    Icon,

    /// <summary>The fill of the box while the pointer rests on the widget.</summary>
    HoveredSurface,

    /// <summary>The fill of the box of a widget that answers nothing.</summary>
    DisabledSurface,

    /// <summary>The colour the glyphs of a widget that answers nothing are drawn in.</summary>
    DisabledForeground,

    /// <summary>How far one notch of the wheel moves what the widget holds.</summary>
    WheelStep,

    /// <summary>A time the widget is driven by, in milliseconds.</summary>
    Delay,

    /// <summary>The fill of a widget holding a value that is refused.</summary>
    RefusedSurface,

    /// <summary>The caret of a field holding the keyboard.</summary>
    Caret,

    /// <summary>What marks the text an input method is still composing.</summary>
    Composition,

    /// <summary>How thick a line the widget draws is.</summary>
    Thickness,

    /// <summary>The grid a chart draws across its plot.</summary>
    Grid,

    /// <summary>The fill a container paints across its whole box.</summary>
    Backdrop,

    /// <summary>The colour the glyphs of a selected row, or of a field's selected text, are drawn in.</summary>
    SelectedForeground,
}
