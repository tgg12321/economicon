// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// The engine's own neutral look: what a widget is drawn with where the theme in use sets that field
/// nothing, which is also what a screen with no theme at all is drawn in. Plain greys that read on a dark
/// screen; a game's look belongs to its own packs (work/m5-themes-text/goal.md, <i>Decisions already made</i>).
/// </summary>
/// <remarks>
/// Public because a host drawing a screen no theme styles has to know what the engine draws it by: the
/// engine's own tools wait out <see cref="TooltipDelay"/> before they look for a tooltip, and a game reads
/// these to write a theme of its own against them.
/// </remarks>
public static class NeutralLook
{
    /// <summary>What text is drawn in where its style sets no foreground.</summary>
    public static Rgba Text => new(222, 222, 222, 255);

    /// <summary>What the glyphs of a widget that answers nothing are drawn in.</summary>
    public static Rgba DisabledText => new(128, 128, 128, 255);

    /// <summary>The fill of a box nothing is doing to: a button's face, a checkbox's box.</summary>
    public static Rgba Surface => new(58, 58, 58, 255);

    /// <summary>The fill of that box while the pointer rests on it.</summary>
    public static Rgba HoveredSurface => new(78, 78, 78, 255);

    /// <summary>The fill of a box the pointer is holding down.</summary>
    public static Rgba PressedSurface => new(38, 38, 38, 255);

    /// <summary>The fill of the box of a widget that answers nothing.</summary>
    public static Rgba DisabledSurface => new(44, 44, 44, 255);

    /// <summary>How far a button's label sits inside its face, in logical units.</summary>
    public static Padding ButtonPadding => new(6, 3, 6, 3);

    /// <summary>
    /// The mark inside a checkbox that is on, which is the ink of text until a theme gives the kind an
    /// accent of its own: the engine ships one accent, for the pressed state.
    /// </summary>
    public static Rgba Tick => Text;

    /// <summary>How wide and how tall a checkbox's box is, in logical units.</summary>
    public static int CheckboxSize => 14;

    /// <summary>How far a checkbox's label sits from its box, in logical units.</summary>
    public static int CheckboxGap => 6;

    /// <summary>The fill behind a whole list or table, which an empty one is all that is left of.</summary>
    public static Rgba Background => new(26, 26, 26, 255);

    /// <summary>The fill behind one row of a list or a table.</summary>
    public static Rgba RowBackground => new(32, 32, 32, 255);

    /// <summary>The fill behind the row a click picked, in place of the row's own.</summary>
    public static Rgba SelectedRow => new(58, 78, 108, 255);

    /// <summary>
    /// The ink the text of that row is drawn in, which is the ink of every other row: the neutral look's
    /// picked fill is a dark blue, so the text that was readable on a row stays readable on it.
    /// </summary>
    public static Rgba SelectedRowText => Text;

    /// <summary>
    /// How far one notch of the wheel moves a scroll container's content, in logical units. Three lines of a
    /// default row, the step desktops have turned a notch into for decades.
    /// </summary>
    public static int WheelStep => 48;

    /// <summary>
    /// The fill behind a chart's plot, under its grid and its series, which is the fill behind a list or a
    /// table: a chart and a table beside it read as one surface until a theme says otherwise.
    /// </summary>
    public static Rgba PlotBackground => Background;

    /// <summary>The grid across that plot, which is a line at each labelled tick of both axes.</summary>
    public static Rgba PlotGrid => new(70, 70, 70, 255);

    /// <summary>The ink the axis labels beside the plot are drawn in.</summary>
    public static Rgba PlotLabels => new(180, 180, 180, 255);

    /// <summary>The ink a chart draws a series or a bar in when neither it nor the theme says.</summary>
    public static Rgba PlotInk => Text;

    /// <summary>The fill of the header of the column a table is sorted by.</summary>
    public static Rgba SortedHeader => new(72, 72, 72, 255);

    /// <summary>The fill behind one header of a tabs widget that is not the chosen one.</summary>
    public static Rgba Header => new(44, 44, 44, 255);

    /// <summary>The fill behind the header of the tab whose content is shown.</summary>
    public static Rgba ChosenHeader => new(58, 58, 58, 255);

    /// <summary>
    /// The face of a field holding a number its range refuses, which is how a refused number is marked
    /// (<see cref="NumberRefusal"/>): the one warm tone of the neutral look, as dark as the greys round it.
    /// </summary>
    public static Rgba RefusedSurface => new(74, 32, 32, 255);

    /// <summary>The caret in a field holding the keyboard, which is the ink of the text it stands in.</summary>
    public static Rgba Caret => Text;

    /// <summary>
    /// The line under what an input method is still composing, which is the ink of the text until a theme
    /// gives it a colour of its own.
    /// </summary>
    public static Rgba Composition => Text;

    /// <summary>
    /// How thick the lines a field draws are, in logical units: its caret, and the line under a composition.
    /// </summary>
    public static int FieldLineThickness => 1;

    /// <summary>
    /// What the widget holding the keyboard is marked out with, drawn round its edges over everything the
    /// widget itself drew: a pale blue that reads against every face the engine draws.
    /// </summary>
    public static Rgba FocusMark => new(150, 180, 220, 255);

    /// <summary>
    /// How thick the focus mark is, in logical units. A theme that marks the focus another way - a field
    /// that shows its caret instead - sets its thickness to nothing and draws no mark.
    /// </summary>
    public static int FocusMarkThickness => 2;

    /// <summary>
    /// How long after a press a second press on the same field still counts as a double click, which selects
    /// the word under it, in milliseconds: the time desktop toolkits settled on.
    /// </summary>
    public static int DoubleClickDelay => 500;

    /// <summary>The fill behind a tooltip's text.</summary>
    public static Rgba TooltipBackground => new(44, 44, 44, 255);

    /// <summary>
    /// How long the pointer rests on a widget before its tooltip opens, in milliseconds: the delay desktop
    /// toolkits settled on.
    /// </summary>
    public static int TooltipDelay => 500;
}
