// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;

namespace Economicon.UI;

/// <summary>
/// The check that nothing a layout writes on a widget goes unread: every field of <see cref="WidgetDef"/> a
/// pack wrote, against the fields the widget's own kind says it reads
/// (<see cref="WidgetType.FieldsItReads"/>). A margin written where the theme is what gives one, or a row
/// height on a kind that shows no rows, is a mistake of the pack, and a modder hears about it at load rather
/// than wondering why the value does nothing (goal.md of work/panel-look, <i>Done when</i>).
/// </summary>
public sealed partial class ScreenLibrary
{
    // The fields of a widget a kind declares, as a def file writes them. The names are duplicated from the
    // kinds that read them, as every stage here names the fields its own faults are about.
    private const string HeadersField = "headers";

    private const string HeaderHeightField = "headerHeight";

    private const string HeaderPaddingField = "headerPadding";

    private const string WholeRangeField = "wholeRange";

    private const string StepRangeField = "stepRange";

    private const string WidestLineField = "widestLine";

    private const string PaddingField = "padding";

    private const string RowHeightField = "rowHeight";

    private const string SeriesField = "series";

    private const string PointsHeldField = "pointsHeld";

    private const string ColumnField = "column";

    private const string ColourField = "colour";

    /// <summary>
    /// One entry per value of <see cref="WidgetFields"/>: the field, the name a layout file writes it under,
    /// and whether one widget's def wrote it. Named and read in the one place, so a field added to
    /// <see cref="WidgetDef"/> and to <see cref="WidgetFields"/> cannot be left with no name to report it
    /// under (WidgetFieldsReadTests). One per library and not one for the process: a presentation assembly
    /// holds no static field of its own, so one process can run many games
    /// (PresentationArchitectureTests.PresentationAssembly_HasNoStaticFieldOfItsOwn).
    /// </summary>
    private readonly ImmutableArray<(WidgetFields Field, string Name, Func<WidgetDef, bool> Written)>
        _everyFieldAKindReads =
        [
            (WidgetFields.Text, TextField, written => written.Text is not null),
            (WidgetFields.Says, SaysField, written => written.Says is not null),
            (WidgetFields.Headers, HeadersField, written => written.Headers is not null),
            (WidgetFields.HeaderHeight, HeaderHeightField, written => written.HeaderHeight is not null),
            (WidgetFields.HeaderPadding, HeaderPaddingField, written => written.HeaderPadding is not null),
            (WidgetFields.WholeRange, WholeRangeField, written => written.WholeRange is not null),
            (WidgetFields.StepRange, StepRangeField, written => written.StepRange is not null),
            (WidgetFields.WidestLine, WidestLineField, written => written.WidestLine is not null),
            (WidgetFields.Padding, PaddingField, written => written.Padding is not null),
            (WidgetFields.Columns, ColumnsField, written => written.Columns is not null),
            (WidgetFields.RowHeight, RowHeightField, written => written.RowHeight is not null),
            (WidgetFields.Series, SeriesField, written => written.Series is not null),
            (WidgetFields.PointsHeld, PointsHeldField, written => written.PointsHeld is not null),
            (WidgetFields.Column, ColumnField, written => written.Column is not null),
            (WidgetFields.Colour, ColourField, written => written.Colour is not null),
        ];

    // Every field the file wrote that the widget's kind reads none of, each with the pack, the file and the
    // line of the value itself. One fault per such field rather than one per widget, so a pack writing two
    // of them hears about both in the one run, as it does of two wrong names.
    private void ReportTheFieldsItsKindReadsNone(WrittenWidget written, int kind, WidgetType? type)
    {
        var reads = type?.FieldsItReads ?? WidgetFields.None;
        foreach (var (field, name, wroteIt) in _everyFieldAKindReads)
        {
            if (!reads.HasFlag(field) && wroteIt(written.Written))
            {
                written.Report(
                    name,
                    ContentErrorKind.FieldTheWidgetKindHasNot,
                    $"A widget of kind '{_types.IdOfKind(kind)}' reads no '{name}', so nothing would read "
                        + $"the one widget '{written.Def.Id}' of screen '{written.Written.Screen}' is "
                        + $"written with. That kind reads {TheFieldsItReads(reads)}.");
            }
        }
    }

    // What the kind does read, so a modder is told where the value belongs instead of only that it is wrong.
    private string TheFieldsItReads(WidgetFields reads)
    {
        if (reads == WidgetFields.None)
        {
            return "none of a widget's own fields";
        }

        var names = new List<string>();
        foreach (var (field, name, _) in _everyFieldAKindReads)
        {
            if (reads.HasFlag(field))
            {
                names.Add($"'{name}'");
            }
        }

        return string.Join(", ", names);
    }
}
