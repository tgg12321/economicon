// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The fields of <see cref="WidgetDef"/> one kind of widget reads of what a layout writes for it, which the
/// kind declares (<see cref="WidgetType.FieldsItReads"/>). A field a layout writes that its widget's kind
/// names none of is read by nobody, which a load reports with the pack, the screen, the widget and the field
/// rather than letting the value go nowhere.
/// </summary>
/// <remarks>
/// Only the fields a kind reads for itself are here. The fields the tree reads for every kind - the screen,
/// the kind, the holder, the width, the height and the style class - belong to no kind and are named none;
/// and a binding, a command, a screen to open and the widget one is about are each declared by a member of
/// their own (<see cref="WidgetType.ShowsBoundValue"/>, <see cref="WidgetType.GivesACommand"/>,
/// <see cref="WidgetType.OpensAScreen"/>, <see cref="WidgetType.BelongsToAnotherWidget"/>) and reported
/// through it. The set is the engine's, not a pack's: these fields are read in code, so a kind with a field
/// of its own declares a def record deriving from <see cref="WidgetDef"/> and reports what it cannot use of
/// that record itself (<see cref="WidgetType.ReportWhatItCannotUse"/>).
/// </remarks>
[Flags]
public enum WidgetFields
{
    /// <summary>None of a widget's own fields, which is what a container the tree lays out reads.</summary>
    None = 0,

    /// <summary><see cref="WidgetDef.Text"/>: a run of text the widget says.</summary>
    Text = 1 << 0,

    /// <summary><see cref="WidgetDef.Says"/>: the ID of a worded text the widget says instead.</summary>
    Says = 1 << 1,

    /// <summary><see cref="WidgetDef.Headers"/>: what a header strip says on each of its headers.</summary>
    Headers = 1 << 2,

    /// <summary><see cref="WidgetDef.HeaderHeight"/>: how high that strip is.</summary>
    HeaderHeight = 1 << 3,

    /// <summary><see cref="WidgetDef.HeaderPadding"/>: how far a header's label sits from its sides.</summary>
    HeaderPadding = 1 << 4,

    /// <summary><see cref="WidgetDef.WholeRange"/>: the whole numbers a number field accepts.</summary>
    WholeRange = 1 << 5,

    /// <summary><see cref="WidgetDef.StepRange"/>: the fixed-point steps it accepts instead.</summary>
    StepRange = 1 << 6,

    /// <summary><see cref="WidgetDef.WidestLine"/>: how far a line of a kind that wraps its own text runs.</summary>
    WidestLine = 1 << 7,

    /// <summary><see cref="WidgetDef.Padding"/>: the space a kind that keeps its own keeps round its text.</summary>
    Padding = 1 << 8,

    /// <summary><see cref="WidgetDef.Columns"/>: the columns a table shows its rows in.</summary>
    Columns = 1 << 9,

    /// <summary><see cref="WidgetDef.RowHeight"/>: how high every row of a kind that shows rows is.</summary>
    RowHeight = 1 << 10,

    /// <summary><see cref="WidgetDef.Series"/>: the series a line chart draws.</summary>
    Series = 1 << 11,

    /// <summary><see cref="WidgetDef.PointsHeld"/>: how many readings each of them holds.</summary>
    PointsHeld = 1 << 12,

    /// <summary><see cref="WidgetDef.Column"/>: which column of its rows a kind that reads one reads.</summary>
    Column = 1 << 13,

    /// <summary><see cref="WidgetDef.Colour"/>: the one colour a kind drawn in its own is drawn in.</summary>
    Colour = 1 << 14,
}
