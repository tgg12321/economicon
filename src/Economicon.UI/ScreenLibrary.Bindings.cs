// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The binding half of the screen library's loading stage: the names a layout file wrote as a binding or a
/// command, resolved against the lookup the build wrote into the screen's view model, and the faults a name
/// that view model has none of leaves behind. Nothing here runs on a frame.
/// </summary>
public sealed partial class ScreenLibrary
{
    // A binding and a command are names of the screen's view model, resolved to that generated lookup's
    // indices here so that a name no view model has is a fault of the pack: the alternative is a widget that
    // opens showing nothing, which is what goal.md of work/m5-layout-files rules out under
    // <i>Decisions already made</i>. The kind of value the widget shows is checked against the kind the
    // property holds for the same reason.
    private void ReportBindingsAndCommandsNoViewModelHas(
        Dictionary<NamespacedId, BoundScreen> declared,
        List<(BoundDef Def, PackWidget Widget)> widgets,
        List<ContentError> faults)
    {
        foreach (var (def, widget) in widgets)
        {
            if (widget.Written is { Binding: null, Command: null, Series: null, ShownWhile: null })
            {
                continue;
            }

            // A widget whose screen is not there was reported already, and the names of a screen that is not
            // there could be checked against nothing.
            if (declared.GetValueOrDefault(widget.Screen) is not { } on)
            {
                continue;
            }

            var type = _types.TypeOf(widget.Kind);
            if (widget.Written.Binding is { } shown)
            {
                ReportTheBinding(def, widget, on, type?.ShowsBoundValue, shown, faults);
            }

            if (widget.Written.Command is { } given)
            {
                ReportTheCommand(def, widget, on, type?.GivesACommand ?? false, given, faults);
            }

            if (widget.Written.Series is { } series)
            {
                ReportTheSeries(def, widget, on, series, faults);
            }

            if (widget.Written.ShownWhile is { } reading)
            {
                ReportTheReadingThatShowsIt(def, widget, on, reading, faults);
            }
        }
    }

    // A widget is on the screen only while one of the view model's readings says so, which is a truth: a name
    // no view model has, or one holding a number or a list, would leave a widget nothing could ever show or
    // hide. Checked here and not against the widget's kind, because every kind reads this field - a container
    // too, which is how a pack hides a line and its button together.
    private static void ReportTheReadingThatShowsIt(
        BoundDef def,
        PackWidget widget,
        BoundScreen on,
        string reading,
        List<ContentError> faults)
    {
        if (TheViewOf(def, widget, on, ShownWhileField, reading, faults) is not { } view)
        {
            return;
        }

        if (!view.TryPropertyNamed(reading, out var property))
        {
            faults.Add(Fault(
                def.WhereOf(ShownWhileField) ?? def.Where,
                def.Id,
                ContentErrorKind.UnknownBinding,
                $"View model {view.ViewName} has no bound property called {reading}. It has "
                    + $"{(view.PropertyNames.Length == 0 ? "none" : view.PropertyNames)}."));
            return;
        }

        var holds = view.KindOf(property);
        if (holds == BoundKind.Truth)
        {
            return;
        }

        faults.Add(Fault(
            def.WhereOf(ShownWhileField) ?? def.Where,
            def.Id,
            ContentErrorKind.BindingOfAnotherKind,
            $"View model {view.ViewName}'s bound property {reading} holds {holds}, and a widget is on the "
                + $"screen while a reading of {BoundKind.Truth} says so."));
    }

    // A series records one number a publication carried, so it binds to a property holding one of the two
    // exact numbers: a property of any other kind, or a name no view model has, would leave a series that
    // records nothing. A series written with no binding records no publication at all and is the game's own
    // to fill, so there is nothing of it to check. Each series on its own, so a file with two wrong hears
    // about both in one run.
    private static void ReportTheSeries(
        BoundDef def,
        PackWidget widget,
        BoundScreen on,
        IReadOnlyList<SeriesDef> series,
        List<ContentError> faults)
    {
        for (var at = 0; at < series.Count; at++)
        {
            var field = $"{LineChartType.SeriesField}[{at}].{BindingField}";
            if (series[at].Binding is not { } shown)
            {
                continue;
            }

            if (TheViewOf(def, widget, on, field, shown, faults) is not { } view)
            {
                continue;
            }

            if (!view.TryPropertyNamed(shown, out var property))
            {
                faults.Add(Fault(
                    def.WhereOf(field) ?? def.Where,
                    def.Id,
                    ContentErrorKind.UnknownBinding,
                    $"View model {view.ViewName} has no bound property called {shown}. It has "
                        + $"{(view.PropertyNames.Length == 0 ? "none" : view.PropertyNames)}."));
                continue;
            }

            var holds = view.KindOf(property);
            if (holds is BoundKind.Whole or BoundKind.FixedPoint)
            {
                continue;
            }

            faults.Add(Fault(
                def.WhereOf(field) ?? def.Where,
                def.Id,
                ContentErrorKind.BindingOfAnotherKind,
                $"View model {view.ViewName}'s bound property {shown} holds {holds}, and a chart's series "
                    + $"records {BoundKind.Whole} or {BoundKind.FixedPoint}."));
        }
    }

    private void ReportTheBinding(
        BoundDef def,
        PackWidget widget,
        BoundScreen on,
        BoundKind? shows,
        string shown,
        List<ContentError> faults)
    {
        if (shows is not { } kind)
        {
            faults.Add(Fault(
                def.WhereOf(BindingField) ?? def.Where,
                def.Id,
                ContentErrorKind.FieldTheWidgetKindHasNot,
                $"A widget of kind '{_types.IdOfKind(widget.Kind)}' shows no bound value, so it is written "
                    + "with no binding."));
            return;
        }

        if (TheViewOf(def, widget, on, BindingField, shown, faults) is not { } view)
        {
            return;
        }

        if (!view.TryPropertyNamed(shown, out var property))
        {
            faults.Add(Fault(
                def.WhereOf(BindingField) ?? def.Where,
                def.Id,
                ContentErrorKind.UnknownBinding,
                $"View model {view.ViewName} has no bound property called {shown}. It has "
                    + $"{(view.PropertyNames.Length == 0 ? "none" : view.PropertyNames)}."));
            return;
        }

        var holds = view.KindOf(property);
        if (holds != kind)
        {
            faults.Add(Fault(
                def.WhereOf(BindingField) ?? def.Where,
                def.Id,
                ContentErrorKind.BindingOfAnotherKind,
                $"View model {view.ViewName}'s bound property {shown} holds {holds}, and a widget of kind "
                    + $"'{_types.IdOfKind(widget.Kind)}' shows {kind}."));
            return;
        }

        ReportColumnsThatAreNotTheRows(def, widget, view, property, shown, faults);
        ReportAColumnTheRowsHaveNot(def, widget, view, property, shown, faults);
    }

    // A kind that reads one column of the rows reads it by number, and the rows it was bound to have their
    // own: a bar chart standing for column 3 of rows of two would throw as the screen opened.
    private void ReportAColumnTheRowsHaveNot(
        BoundDef def,
        PackWidget widget,
        ViewModelType view,
        int property,
        string shown,
        List<ContentError> faults)
    {
        if (_types.TypeOf(widget.Kind)?.ColumnReadOfTheRows(widget.Written) is not { } reads)
        {
            return;
        }

        var holds = view.ColumnsOf(property);
        if (reads < holds)
        {
            return;
        }

        faults.Add(Fault(
            def.WhereOf(BarChartType.ColumnField) ?? def.Where,
            def.Id,
            ContentErrorKind.BindingOfAnotherKind,
            $"A widget of kind '{_types.IdOfKind(widget.Kind)}' reads column {reads} of the rows it is "
                + $"bound to, and view model {view.ViewName}'s bound property {shown} holds rows of "
                + $"{holds}, counted from zero."));
    }

    // A widget showing rows shows them in a fixed number of columns, and the rows it is bound to have their
    // own: a table one column short, or a list bound to rows of several, would throw as the screen opened,
    // which is exactly what a load is for (.claude/rules/moddability.md).
    private void ReportColumnsThatAreNotTheRows(
        BoundDef def,
        PackWidget widget,
        ViewModelType view,
        int property,
        string shown,
        List<ContentError> faults)
    {
        if (_types.TypeOf(widget.Kind)?.ColumnsShown(widget.Written) is not { } shows)
        {
            return;
        }

        var holds = view.ColumnsOf(property);
        if (shows == holds)
        {
            return;
        }

        faults.Add(Fault(
            def.WhereOf(BindingField) ?? def.Where,
            def.Id,
            ContentErrorKind.BindingOfAnotherKind,
            $"A widget of kind '{_types.IdOfKind(widget.Kind)}' shows {shows} "
                + $"{(shows == 1 ? "column" : "columns")}, and view model {view.ViewName}'s bound property "
                + $"{shown} holds rows of {holds}."));
    }

    private void ReportTheCommand(
        BoundDef def,
        PackWidget widget,
        BoundScreen on,
        bool gives,
        string given,
        List<ContentError> faults)
    {
        if (!gives)
        {
            faults.Add(Fault(
                def.WhereOf(CommandField) ?? def.Where,
                def.Id,
                ContentErrorKind.FieldTheWidgetKindHasNot,
                $"A click on a widget of kind '{_types.IdOfKind(widget.Kind)}' gives no command, so it is "
                    + "written with none."));
            return;
        }

        if (TheViewOf(def, widget, on, CommandField, given, faults) is not { } view)
        {
            return;
        }

        if (!view.TryCommandNamed(given, out _))
        {
            faults.Add(Fault(
                def.WhereOf(CommandField) ?? def.Where,
                def.Id,
                ContentErrorKind.UnknownBinding,
                $"View model {view.ViewName} has no bound command called {given}. It has "
                    + $"{(view.CommandNames.Length == 0 ? "none" : view.CommandNames)}."));
        }
    }

    // A screen that names no view model has no names for its widgets to be bound to, and one that names a
    // view model nothing registered was reported where the screen was read.
    private static ViewModelType? TheViewOf(
        BoundDef def,
        PackWidget widget,
        BoundScreen on,
        string field,
        string name,
        List<ContentError> faults)
    {
        if (on.View is { } view)
        {
            return view;
        }

        if (!on.NamesAView)
        {
            faults.Add(Fault(
                def.WhereOf(field) ?? def.Where,
                def.Id,
                ContentErrorKind.UnknownBinding,
                $"Widget '{widget.Id}' names '{name}', and screen '{on.Screen.Id}' names no view model for "
                    + "its widgets to read."));
        }

        return null;
    }
}
