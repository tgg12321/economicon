// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The checks over the IDs one layout names another def by: the screen a widget is on, the widget that holds
/// it, the widget it is about and the screen a press on it opens. Each is a <c>pack:name</c> the load has to
/// have something for, and each is reported at the field and line that named it. Apart from
/// <c>ScreenLibrary.Load.cs</c>, which reads the defs, so neither file outgrows the length the guard scan
/// allows.
/// </summary>
public sealed partial class ScreenLibrary
{
    // A widget is on a screen a screen def of the same load declares and is held by a widget of that same
    // screen: without either it is on no screen anything can open, and the ID named is almost always a typo
    // for one that is there.
    private static void ReportScreensAndHoldersThatAreNotThere(
        Dictionary<NamespacedId, BoundScreen> declared,
        List<(BoundDef Def, PackWidget Widget)> widgets,
        Dictionary<NamespacedId, PackWidget> named,
        List<ContentError> faults)
    {
        foreach (var (def, widget) in widgets)
        {
            if (!declared.ContainsKey(widget.Screen))
            {
                faults.Add(Fault(
                    def.WhereOf(ScreenField) ?? def.Where,
                    def.Id,
                    ContentErrorKind.ScreenNotDeclared,
                    $"'{widget.Screen}' is no screen any pack of this load declares."));
            }

            if (widget.Holder is { } holder)
            {
                ReportAWidgetThatIsNotThere(def, widget, named, holder, HolderField, "held by", faults);
            }

            if (widget.BelongsTo is { } about)
            {
                ReportAWidgetThatIsNotThere(def, widget, named, about, BelongsToField, "about", faults);
            }

            if (widget.Opens is { } opens && !declared.ContainsKey(opens))
            {
                faults.Add(Fault(
                    def.WhereOf(OpensField) ?? def.Where,
                    def.Id,
                    ContentErrorKind.ScreenNotDeclared,
                    $"'{opens}' is no screen any pack of this load declares, so a press on this widget "
                        + "would open none."));
            }
        }
    }

    // The holder and the widget a tooltip is about are both widgets of the same screen, named by ID, so one
    // check serves them: <paramref name="role"/> is what the named widget is to this one.
    private static void ReportAWidgetThatIsNotThere(
        BoundDef def,
        PackWidget widget,
        Dictionary<NamespacedId, PackWidget> named,
        NamespacedId id,
        string field,
        string role,
        List<ContentError> faults)
    {
        var message = named.GetValueOrDefault(id) switch
        {
            null => $"'{id}' is no widget any pack of this load declares.",
            { Screen: var on } when !on.Equals(widget.Screen) =>
                $"'{id}' is a widget of screen '{on}', and a widget is {role} one of its own screen, "
                    + $"which is '{widget.Screen}'.",
            _ => null,
        };

        if (message is not null)
        {
            faults.Add(Fault(
                def.WhereOf(field) ?? def.Where, def.Id, ContentErrorKind.WidgetNotOnTheScreen, message));
        }
    }
}
