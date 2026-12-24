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
        List<BoundScreen> screens,
        List<(BoundDef Def, PackWidget Widget)> widgets,
        ICollection<ContentError> faults)
    {
        foreach (var (def, widget) in widgets)
        {
            if (widget.Written is { Binding: null, Command: null })
            {
                continue;
            }

            // A widget whose screen is not there was reported already, and the names of a screen that is not
            // there could be checked against nothing.
            if (TheScreenNamed(screens, widget.Screen) is not { } on)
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
        }
    }

    private void ReportTheBinding(
        BoundDef def,
        PackWidget widget,
        BoundScreen on,
        BoundKind? shows,
        string shown,
        ICollection<ContentError> faults)
    {
        if (shows is not { } kind)
        {
            faults.Add(Fault(
                def.WhereOf(BindingField) ?? def.Where,
                def.Id,
                ContentErrorKind.UnknownField,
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
                ContentErrorKind.MissingReference,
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
                ContentErrorKind.WrongFieldType,
                $"View model {view.ViewName}'s bound property {shown} holds {holds}, and a widget of kind "
                    + $"'{_types.IdOfKind(widget.Kind)}' shows {kind}."));
            return;
        }

        ReportColumnsThatAreNotTheRows(def, widget, view, property, shown, faults);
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
        ICollection<ContentError> faults)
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
            ContentErrorKind.WrongFieldType,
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
        ICollection<ContentError> faults)
    {
        if (!gives)
        {
            faults.Add(Fault(
                def.WhereOf(CommandField) ?? def.Where,
                def.Id,
                ContentErrorKind.UnknownField,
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
                ContentErrorKind.MissingReference,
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
        ICollection<ContentError> faults)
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
                ContentErrorKind.MissingReference,
                $"Widget '{widget.Id}' names '{name}', and screen '{on.Screen.Id}' names no view model for "
                    + "its widgets to read."));
        }

        return null;
    }

    private static BoundScreen? TheScreenNamed(List<BoundScreen> screens, NamespacedId id)
    {
        foreach (var screen in screens)
        {
            if (screen.Screen.Id.Equals(id))
            {
                return screen;
            }
        }

        return null;
    }
}
