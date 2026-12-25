// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

// What the names in a layout file turn out to point at, checked once the whole load has been read: a widget
// is on a screen some pack of the load declares, is held by a widget of that same screen, and a press on it
// opens a screen that is there. These run over the load by lookup rather than by walking it, so a screen of
// thousands of widgets costs no more per widget to check than a small one.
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

            if (widget.Opens is { } opened && !declared.ContainsKey(opened))
            {
                faults.Add(Fault(
                    def.WhereOf(OpensField) ?? def.Where,
                    def.Id,
                    ContentErrorKind.ScreenNotDeclared,
                    $"'{opened}' is no screen any pack of this load declares, so a press on this widget "
                        + "would open none."));
            }

            if (widget.Holder is { } holder)
            {
                ReportAWidgetThatIsNotThere(def, widget, named, holder, HolderField, "held by", faults);
            }

            if (widget.BelongsTo is { } about)
            {
                ReportAWidgetThatIsNotThere(def, widget, named, about, BelongsToField, "about", faults);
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

    // The load's widgets by the ID their def was written under, and its screens by theirs, so a screen of
    // thousands of widgets costs no more per widget to check than a small one
    // (work/m5-layout-files/progress.md, T14). Two defs of one ID are the content database's own fault to
    // report, so the first of them is kept here, which is the one a walk over the load would have found.
    private static Dictionary<NamespacedId, PackWidget> TheWidgetsByTheirId(
        List<(BoundDef Def, PackWidget Widget)> widgets)
    {
        var named = new Dictionary<NamespacedId, PackWidget>(widgets.Count);
        foreach (var (_, widget) in widgets)
        {
            named.TryAdd(widget.Id, widget);
        }

        return named;
    }

    private static Dictionary<NamespacedId, BoundScreen> TheScreensByTheirId(List<BoundScreen> screens)
    {
        var declared = new Dictionary<NamespacedId, BoundScreen>(screens.Count);
        foreach (var screen in screens)
        {
            declared.TryAdd(screen.Screen.Id, screen);
        }

        return declared;
    }
}
