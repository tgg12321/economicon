// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// How deeply a layout's widgets may hold each other: a screen nested deeper than any screen needs, and
/// widgets holding each other in a circle, which no screen's root would ever reach. Both come out of one
/// walk from each widget up through its holders.
/// </summary>
public sealed partial class ScreenLibrary
{
    /// <summary>
    /// How many widgets deep a screen may be nested. The same depth the content reader allows a file
    /// (<c>ContentReader.MaxDepth</c>): far past any screen a game shows, and shallow enough that nothing
    /// walking a screen from a widget up to its root can run long.
    /// </summary>
    public const int MostNesting = 64;

    // Widgets holding each other in a circle sit under no screen's root, so nothing opening the screen would
    // ever reach them; a widget nested past MostNesting is a file nesting far deeper than any screen needs.
    // Both come out of one walk from each widget up through its holders.
    private static void ReportWidgetsHeldTooDeepOrInACircle(
        List<(BoundDef Def, PackWidget Widget)> widgets,
        Dictionary<NamespacedId, PackWidget> named,
        List<ContentError> faults)
    {
        // Every widget of a circle is held by itself around it, so the walk below finds the circle again from
        // each of them. One mistake reads as one fault, so the widgets of a circle already reported are kept
        // and passed over. Only membership is asked of this, never its order, so what a load reports stays
        // the same on every machine (.claude/rules/determinism.md).
        var inACircleAlready = new HashSet<NamespacedId>();
        foreach (var (def, widget) in widgets)
        {
            if (inACircleAlready.Contains(widget.Id))
            {
                continue;
            }

            var walked = widget;
            for (var depth = 0; depth <= MostNesting; depth++)
            {
                if (walked.Holder is not { } holder || named.GetValueOrDefault(holder) is not { } next)
                {
                    break;
                }

                if (next.Id.Equals(widget.Id))
                {
                    KeepTheCircleFrom(widget, named, inACircleAlready);
                    faults.Add(Fault(
                        def.WhereOf(HolderField) ?? def.Where,
                        def.Id,
                        ContentErrorKind.WidgetsHoldEachOther,
                        $"Widget '{widget.Id}' is held by itself, around a circle of widgets holding each "
                            + "other, so no screen's root holds any widget of that circle."));
                    break;
                }

                if (depth == MostNesting)
                {
                    faults.Add(Fault(
                        def.WhereOf(HolderField) ?? def.Where,
                        def.Id,
                        ContentErrorKind.WidgetNestedTooDeep,
                        $"Widget '{widget.Id}' is held more than {MostNesting} widgets deep, which is deeper "
                            + "than any screen needs."));
                    break;
                }

                walked = next;
            }
        }
    }

    // Keeps every widget of the circle this one is in: the walk that found the circle ended where it
    // started, so following the holders from here comes back here, and the set stops the walk.
    private static void KeepTheCircleFrom(
        PackWidget widget,
        Dictionary<NamespacedId, PackWidget> named,
        HashSet<NamespacedId> inACircleAlready)
    {
        var walked = widget;
        while (inACircleAlready.Add(walked.Id))
        {
            if (walked.Holder is not { } holder || named.GetValueOrDefault(holder) is not { } next)
            {
                return;
            }

            walked = next;
        }
    }
}
