// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The look and the wording a layout names: the style class a widget is styled by and the text it says by ID,
/// both checked against the style and wording defs of the same load, because a typo in either would leave a
/// widget nothing styles or a widget showing an ID to a player (work/m5-layout-files/progress.md, T8).
/// </summary>
public sealed partial class ScreenLibrary
{
    // The fields these checks point at, as a def file writes them.
    private const string SaysField = "says";

    private const string TextField = "text";

    private const string StyleClassField = "styleClass";

    // No kind reads both a run of text of its own and the ID of a worded text, so a widget written with
    // both says two things and one of them would be quietly dropped. Checked here rather than per kind,
    // because a run of text and a wording are the same field to every kind that shows text.
    private static void ReportAWidgetSayingTwoThings(WrittenWidget written)
    {
        if (written.Written is { Text: not null, Says: not null })
        {
            written.Report(
                SaysField,
                ContentErrorKind.FieldTheWidgetKindHasNot,
                "A widget says a run of text of its own or the wording of a text it names, not both: this "
                    + $"one is written with a '{TextField}' and a '{SaysField}'.");
        }
    }

    // A style class and a text ID name something the load's own packs declare, so a typo in either is a
    // fault of the pack and not a widget nothing styles or a widget showing an ID to a player. Both are
    // checked over the defs the load bound, so the theme and wording stages need not have run at all: the
    // engine's own tool reads layouts without them (ContentCommand.TheDefsOf).
    private void ReportLooksAndWordingsNothingDeclares(
        List<(BoundDef Def, PackWidget Widget)> widgets,
        List<StyleDef> styled,
        HashSet<string> worded,
        List<ContentError> faults)
    {
        foreach (var (def, widget) in widgets)
        {
            if (widget.Written.StyleClass is { } styleClass
                && !AnyStyleSets(styled, _types.IdOfKind(widget.Kind), styleClass))
            {
                faults.Add(Fault(
                    def.WhereOf(StyleClassField) ?? def.Where,
                    def.Id,
                    ContentErrorKind.StyleClassNothingStyles,
                    $"No style of any theme of this load sets class '{styleClass}' on a widget of kind "
                        + $"'{_types.IdOfKind(widget.Kind)}', so nothing would style this widget by it."));
            }

            if (widget.Said is { } said && !worded.Contains(said.ToString()))
            {
                faults.Add(Fault(
                    def.WhereOf(SaysField) ?? def.Where,
                    def.Id,
                    ContentErrorKind.TextNothingWords,
                    $"'{said}' is no text any pack of this load words, so this widget would show that ID "
                        + "itself rather than a line of the game."));
            }
        }
    }

    // Whether a style of the load sets this class on this kind of widget. A class is checked against the
    // kind it is written on, because a class a theme sets on another kind would leave this widget drawn in
    // the plain style of its own. The theme is not checked: a game may switch themes, and a class one theme
    // sets is a class the layout may name.
    private static bool AnyStyleSets(List<StyleDef> styled, NamespacedId kind, string styleClass)
    {
        foreach (var style in styled)
        {
            if (string.Equals(style.StyleClass, styleClass, StringComparison.Ordinal)
                && string.Equals(style.Widget, kind.ToString(), StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
