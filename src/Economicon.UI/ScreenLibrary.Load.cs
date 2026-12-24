// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The loading half of the screen library: reading a load's screen and widget defs, checking every value a def
/// file wrote as text, and the faults a def that names nothing the engine has leaves behind. Nothing here runs
/// on a frame.
/// </summary>
public sealed partial class ScreenLibrary
{
    /// <summary>
    /// How many widgets deep a screen may be nested. The same depth the content reader allows a file
    /// (<c>ContentReader.MaxDepth</c>): far past any screen a game shows, and shallow enough that nothing
    /// walking a screen from a widget up to its root can run long.
    /// </summary>
    public const int MostNesting = 64;

    // The fields a fault is about, as a def file writes them: the loader keeps a field's place under the name
    // the file used, so an error points at the value and not only at the def.
    private const string ScreenField = "screen";

    private const string KindField = "kind";

    private const string HolderField = "holder";

    private const string BelongsToField = "belongsTo";

    private const string ViewField = "view";

    private const string BindingField = "binding";

    private const string CommandField = "command";

    private const string WidthField = "width";

    private const string HeightField = "height";

    /// <summary>
    /// Reads the screen and widget defs of a load into this library, as a loading stage: a value that is no
    /// ID, a widget of a kind nothing registered, a widget on a screen no pack declares, a widget held by one
    /// that is not there or is on another screen, widgets holding each other in a circle, a widget nested
    /// deeper than <see cref="MostNesting"/>, and whatever a kind cannot use of what was written for it are
    /// each reported with the pack, file and line of that value. Every mistake of every layout of the load is
    /// reported in the one run that reads them, in the order a modder reads the files. A load that reported
    /// anything publishes nothing, so the screens already in use stay in use.
    /// </summary>
    /// <param name="defs">Every def of the pack set, bound, in load order.</param>
    /// <param name="faults">Where the stage reports what it finds.</param>
    public void Load(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(faults);

        var found = new List<ContentError>();
        var screens = new List<BoundScreen>();
        var widgets = new List<(BoundDef Def, PackWidget Widget)>();
        foreach (var def in defs.IsDefault ? ImmutableArray<BoundDef>.Empty : defs)
        {
            switch (def.Value)
            {
                case ScreenDef written:
                    screens.Add(TheScreen(def, written, found));
                    break;

                case WidgetDef written when TheWidget(def, written, found) is { } widget:
                    widgets.Add((def, widget));
                    break;

                default:
                    break;
            }
        }

        ReportScreensAndHoldersThatAreNotThere(screens, widgets, found);
        ReportWidgetsHeldTooDeepOrInACircle(widgets, found);
        ReportBindingsAndCommandsNoViewModelHas(screens, widgets, found);
        if (found.Count > 0)
        {
            ReportInFileOrder(found, faults);
            return;
        }

        _loaded = new Loaded(
            [.. screens.Select(static screen => screen.Screen).OrderBy(static screen => screen.Id)],
            [.. widgets.Select(static read => read.Widget)]);
    }

    // The stage walks the defs once per thing it checks - what each def wrote, then the screens and holders
    // they name, then their bindings - so what it found comes out grouped by check and not by where it is.
    // A modder fixes a file from top to bottom, so the faults are put back into the order of the files they
    // are in before they are reported, by pack ID and then by place, which is the order the stages before
    // this one report in (ContentError.ByPlace). That order is the same on every machine.
    private static void ReportInFileOrder(List<ContentError> found, ICollection<ContentError> faults)
    {
        foreach (var fault in found
            .OrderBy(fault => fault.Where.Pack, StringComparer.Ordinal)
            .ThenBy(fault => fault.Where.Path, StringComparer.Ordinal)
            .ThenBy(fault => fault.Where.Line)
            .ThenBy(fault => fault.Where.Column))
        {
            faults.Add(fault);
        }
    }

    // The screen and the view model it names, resolved once: every binding of the screen is checked against
    // that one lookup, and a view model nothing registered is reported here rather than per bound widget.
    private BoundScreen TheScreen(BoundDef def, ScreenDef written, List<ContentError> faults)
    {
        if (written.View is null)
        {
            return new BoundScreen(new PackScreen { Id = def.Id, Where = def.Where }, null, false);
        }

        // A view the file named but wrote wrongly was reported as that, so the screen counts as naming one:
        // reporting its bound widgets as being on a screen that names none would say the same thing again.
        var reported = faults.Count;
        var view = TheId(def, ViewField, written.View, faults);
        if (faults.Count > reported)
        {
            return new BoundScreen(new PackScreen { Id = def.Id, Where = def.Where }, null, true);
        }

        var registered = _views.TypeNamed(view);
        if (registered is null)
        {
            faults.Add(Fault(
                def.WhereOf(ViewField) ?? def.Where,
                def.Id,
                ContentErrorKind.UnknownViewModel,
                $"'{view}' is no view model this game registered. Registered: {_views.TheRegisteredIds()}."));
        }

        return new BoundScreen(
            new PackScreen { Id = def.Id, Where = def.Where, View = view }, registered, true);
    }

    private PackWidget? TheWidget(BoundDef def, WidgetDef written, List<ContentError> faults)
    {
        var reported = faults.Count;
        var screen = TheId(def, ScreenField, written.Screen, faults);
        var kind = TheKind(def, TheId(def, KindField, written.Kind, faults), faults);
        var holder = written.Holder is null ? (NamespacedId?)null : TheId(def, HolderField, written.Holder, faults);
        var about = written.BelongsTo is null
            ? (NamespacedId?)null
            : TheId(def, BelongsToField, written.BelongsTo, faults);
        if (faults.Count > reported)
        {
            return null;
        }

        if (about is not null && !(_types.TypeOf(kind)?.BelongsToAnotherWidget ?? false))
        {
            faults.Add(Fault(
                def.WhereOf(BelongsToField) ?? def.Where,
                def.Id,
                ContentErrorKind.FieldTheWidgetKindHasNot,
                $"A widget of kind '{_types.IdOfKind(kind)}' is about nothing but itself, so it is written "
                    + $"with no '{BelongsToField}'."));
            return null;
        }

        var asWritten = new WrittenWidget
        {
            Written = written,
            Def = def,
            Faults = faults,
        };

        ReportABoxNoTreeCanLayOut(asWritten);

        // Only the kind knows what it cannot use of what was written for it, and only a kind that is there
        // can be asked. Containers have no kind object at all and read nothing.
        _types.TypeOf(kind)?.ReportWhatItCannotUse(asWritten);

        return faults.Count > reported
            ? null
            : new PackWidget
            {
                Id = def.Id,
                Where = def.Where,
                Screen = screen,
                Kind = kind,
                Holder = holder,
                BelongsTo = about,
                Written = written,
            };
    }

    // The box the tree lays every widget out in is the library's to read, whatever the kind reads of the
    // rest: a width or a height of no pixels at all is the widget asking for none, so neither field has to
    // be there at all.
    private static void ReportABoxNoTreeCanLayOut(WrittenWidget written)
    {
        written.ReportASizeItCannotUse(
            WidthField, written.Written.Width, least: 0, says: "A widget is as wide as its 'width' asks.");
        written.ReportASizeItCannotUse(
            HeightField, written.Written.Height, least: 0, says: "A widget is as high as its 'height' asks.");
    }

    private int TheKind(BoundDef def, NamespacedId kind, List<ContentError> faults)
    {
        var index = _types.IndexOf(kind);
        if (index >= 0)
        {
            return index;
        }

        faults.Add(Fault(
            def.WhereOf(KindField) ?? def.Where,
            def.Id,
            ContentErrorKind.UnknownWidgetKind,
            $"'{kind}' is no kind of widget this game registered. Registered: {TheRegisteredKinds()}."));
        return 0;
    }

    private string TheRegisteredKinds() =>
        string.Join(", ", Enumerable.Range(0, _types.Count).Select(kind => _types.IdOfKind(kind).ToString()));

    private static NamespacedId TheId(
        BoundDef def, string field, string written, List<ContentError> faults)
    {
        if (NamespacedId.ReasonItIsNotAnId(written) is not { } reason)
        {
            return new NamespacedId(written);
        }

        faults.Add(Fault(
            def.WhereOf(field) ?? def.Where,
            def.Id,
            ContentErrorKind.WrongFieldType,
            $"'{written}' is no '{field}': it is named 'pack:name', and {reason}."));
        return default;
    }

    // A widget is on a screen a screen def of the same load declares and is held by a widget of that same
    // screen: without either it is on no screen anything can open, and the ID named is almost always a typo
    // for one that is there.
    private static void ReportScreensAndHoldersThatAreNotThere(
        List<BoundScreen> screens,
        List<(BoundDef Def, PackWidget Widget)> widgets,
        List<ContentError> faults)
    {
        foreach (var (def, widget) in widgets)
        {
            if (!screens.Any(screen => screen.Screen.Id.Equals(widget.Screen)))
            {
                faults.Add(Fault(
                    def.WhereOf(ScreenField) ?? def.Where,
                    def.Id,
                    ContentErrorKind.ScreenNotDeclared,
                    $"'{widget.Screen}' is no screen any pack of this load declares."));
            }

            if (widget.Holder is { } holder)
            {
                ReportAWidgetThatIsNotThere(def, widget, widgets, holder, HolderField, "held by", faults);
            }

            if (widget.BelongsTo is { } about)
            {
                ReportAWidgetThatIsNotThere(def, widget, widgets, about, BelongsToField, "about", faults);
            }
        }
    }

    // The holder and the widget a tooltip is about are both widgets of the same screen, named by ID, so one
    // check serves them: <paramref name="role"/> is what the named widget is to this one.
    private static void ReportAWidgetThatIsNotThere(
        BoundDef def,
        PackWidget widget,
        List<(BoundDef Def, PackWidget Widget)> widgets,
        NamespacedId named,
        string field,
        string role,
        List<ContentError> faults)
    {
        var message = TheWidgetNamed(widgets, named) switch
        {
            null => $"'{named}' is no widget any pack of this load declares.",
            { Screen: var on } when !on.Equals(widget.Screen) =>
                $"'{named}' is a widget of screen '{on}', and a widget is {role} one of its own screen, "
                    + $"which is '{widget.Screen}'.",
            _ => null,
        };

        if (message is not null)
        {
            faults.Add(Fault(
                def.WhereOf(field) ?? def.Where, def.Id, ContentErrorKind.WidgetNotOnTheScreen, message));
        }
    }

    // Widgets holding each other in a circle sit under no screen's root, so nothing opening the screen would
    // ever reach them; a widget nested past MostNesting is a file nesting far deeper than any screen needs.
    // Both come out of one walk from each widget up through its holders.
    private static void ReportWidgetsHeldTooDeepOrInACircle(
        List<(BoundDef Def, PackWidget Widget)> widgets, List<ContentError> faults)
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
                if (walked.Holder is not { } holder || TheWidgetNamed(widgets, holder) is not { } next)
                {
                    break;
                }

                if (next.Id.Equals(widget.Id))
                {
                    KeepTheCircleFrom(widget, widgets, inACircleAlready);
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
        List<(BoundDef Def, PackWidget Widget)> widgets,
        HashSet<NamespacedId> inACircleAlready)
    {
        var walked = widget;
        while (inACircleAlready.Add(walked.Id))
        {
            if (walked.Holder is not { } holder || TheWidgetNamed(widgets, holder) is not { } next)
            {
                return;
            }

            walked = next;
        }
    }

    private static PackWidget? TheWidgetNamed(
        List<(BoundDef Def, PackWidget Widget)> widgets, NamespacedId id)
    {
        foreach (var (_, widget) in widgets)
        {
            if (widget.Id.Equals(id))
            {
                return widget;
            }
        }

        return null;
    }

    private static ContentError Fault(
        ContentLocation where, NamespacedId about, ContentErrorKind kind, string message) =>
        new(kind, ContentStage.Checks, where, message) { Ids = [about.ToString()] };

    /// <summary>
    /// One screen of the load and the view model its file named, resolved once as it was read.
    /// <paramref name="NamesAView"/> is true for a file that named one even where nothing could be resolved
    /// from the name, so one mistake in it is reported once.
    /// </summary>
    private sealed record BoundScreen(PackScreen Screen, ViewModelType? View, bool NamesAView);
}
