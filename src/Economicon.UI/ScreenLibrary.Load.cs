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
    // The fields a fault is about, as a def file writes them: the loader keeps a field's place under the name
    // the file used, so an error points at the value and not only at the def.
    private const string ScreenField = "screen";

    private const string KindField = "kind";

    private const string HolderField = "holder";

    private const string BelongsToField = "belongsTo";

    private const string ViewField = "view";

    private const string ShowsField = "shows";

    private const string HoldsField = "holds";

    private const string ColumnsField = "columns";

    private const string CountField = "count";

    // The kinds of value a declaration may say one holds, in a message about one that named none of them.
    private const string TheKindsAValueHolds = "text, whole, fixedPoint, truth or rows";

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
        var styled = new List<StyleDef>();
        var worded = new HashSet<string>(StringComparer.Ordinal);
        var declaredViews = TheViewsDeclared(defs, found);
        foreach (var def in defs.IsDefault ? ImmutableArray<BoundDef>.Empty : defs)
        {
            switch (def.Value)
            {
                case ScreenDef written:
                    screens.Add(TheScreen(def, written, declaredViews, found));
                    break;

                case WidgetDef written when TheWidget(def, written, found) is { } widget:
                    widgets.Add((def, widget));
                    break;

                case StyleDef written:
                    styled.Add(written);
                    break;

                case TextDef written:
                    worded.Add(written.Text);
                    break;

                default:
                    break;
            }
        }

        // The checks below name widgets and screens by ID, and look them up rather than walk the load.
        var declared = TheScreensByTheirId(screens);
        var named = TheWidgetsByTheirId(widgets);
        ReportLooksAndWordingsNothingDeclares(widgets, styled, worded, found);
        ReportScreensAndHoldersThatAreNotThere(declared, widgets, named, found);
        ReportWidgetsHeldTooDeepOrInACircle(widgets, named, found);
        ReportBindingsAndCommandsNoViewModelHas(declared, widgets, found);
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
    // that one lookup, and a view model neither registered nor declared is reported here rather than per
    // bound widget.
    private BoundScreen TheScreen(
        BoundDef def,
        ScreenDef written,
        Dictionary<NamespacedId, ViewModelType> declaredViews,
        List<ContentError> faults)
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

        // A registration is the lookup a game actually binds through, so it is the one a screen is checked
        // against wherever there is one; what a pack declared stands in for it in a run with no game behind
        // it, which is how a tool reads a pack of screens at all (ViewDef).
        var resolved = _views.TypeNamed(view) ?? declaredViews.GetValueOrDefault(view);
        if (resolved is null)
        {
            faults.Add(Fault(
                def.WhereOf(ViewField) ?? def.Where,
                def.Id,
                ContentErrorKind.UnknownViewModel,
                $"'{view}' is no view model this game registered and no pack of this load declares one. "
                    + $"Registered: {_views.TheRegisteredIds()}. Declared: {TheDeclaredIds(declaredViews)}."));
        }

        return new BoundScreen(
            new PackScreen { Id = def.Id, Where = def.Where, View = view }, resolved, true);
    }

    // The view models the packs declared, for a message about one a screen named that is not among them.
    // Sorted, because a dictionary is not read in a fixed order and a message is output (determinism rule).
    private static string TheDeclaredIds(Dictionary<NamespacedId, ViewModelType> declaredViews) =>
        declaredViews.Count == 0
            ? "none"
            : string.Join(
                ", ",
                declaredViews.Keys.Select(id => id.ToString()).Order(StringComparer.Ordinal));

    // A pack says in data what its screens read, so the screens of a pack can be checked with no game behind
    // them. Read before the screens themselves, because a view def may be written after the screen that names
    // it and a screen is resolved as it is read. Every value of every declaration is read, so one with two
    // mistakes in it reports both; a declaration that reported anything brings no view model, and the screens
    // naming it are reported as naming one nothing has - what an empty declaration would say, said once.
    private static Dictionary<NamespacedId, ViewModelType> TheViewsDeclared(
        ImmutableArray<BoundDef> defs, List<ContentError> faults)
    {
        var declared = new Dictionary<NamespacedId, ViewModelType>();
        foreach (var def in defs.IsDefault ? ImmutableArray<BoundDef>.Empty : defs)
        {
            if (def.Value is not ViewDef written)
            {
                continue;
            }

            var reported = faults.Count;
            var shows = written.Shows ?? [];
            var names = ImmutableArray.CreateBuilder<string>(shows.Count);
            var kinds = ImmutableArray.CreateBuilder<BoundKind>(shows.Count);
            var columns = ImmutableArray.CreateBuilder<int>(shows.Count);
            for (var at = 0; at < shows.Count; at++)
            {
                var shown = shows[at];
                names.Add(shown.Name);
                kinds.Add(TheBoundKind(def, at, shown.Holds, faults) ?? default);
                columns.Add(TheColumns(def, at, shown.Columns, faults));
            }

            if (faults.Count == reported)
            {
                // Two defs of one ID are the def loader's own fault to report, and the first of them is the
                // one every other index of this stage keeps (T14).
                declared.TryAdd(
                    def.Id,
                    ViewModelType.Declared(
                        def.Id,
                        names.DrainToImmutable(),
                        kinds.DrainToImmutable(),
                        columns.DrainToImmutable(),
                        [.. written.Gives ?? []]));
            }
        }

        return declared;
    }

    // The kind of value a declaration wrote, which is one of the kinds a widget has a reader for: anything
    // else would leave a binding resolved to a value nothing can show.
    private static BoundKind? TheBoundKind(BoundDef def, int at, string written, List<ContentError> faults)
    {
        var kind = written switch
        {
            "text" => BoundKind.Text,
            "whole" => BoundKind.Whole,
            "fixedPoint" => BoundKind.FixedPoint,
            "truth" => BoundKind.Truth,
            "rows" => BoundKind.Rows,
            _ => (BoundKind?)null,
        };

        if (kind is not null)
        {
            return kind;
        }

        faults.Add(Fault(
            def.WhereOf($"{ShowsField}[{at}].{HoldsField}") ?? def.Where,
            def.Id,
            ContentErrorKind.WrongFieldType,
            $"'{written}' is no '{HoldsField}': a view model's value holds {TheKindsAValueHolds}."));
        return null;
    }

    // A row of more columns than a list may hold is a row no table of any file could ever show. A value that
    // wrote none holds rows of none, which is every kind but rows and a table-less row of rows.
    private static int TheColumns(BoundDef def, int at, ColumnCountDef? written, List<ContentError> faults)
    {
        if (written is not { Count: var columns })
        {
            return 0;
        }

        if (columns is >= 0 and <= DefSet.MaxListLength)
        {
            return (int)columns;
        }

        faults.Add(Fault(
            def.WhereOf($"{ShowsField}[{at}].{ColumnsField}.{CountField}") ?? def.Where,
            def.Id,
            ContentErrorKind.FieldOutOfRange,
            FormattableString.Invariant(
                $"{columns} is no number of columns. A value holds rows of 0 to {DefSet.MaxListLength}.")));
        return 0;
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
        var said = written.Says is null ? (NamespacedId?)null : TheId(def, SaysField, written.Says, faults);
        if (faults.Count > reported)
        {
            return null;
        }

        if (about is not null && ReportAKindThatIsAboutNoWidget(def, kind, faults))
        {
            return null;
        }

        var asWritten = new WrittenWidget
        {
            Written = written,
            Def = def,
            Faults = faults,
        };

        ReportABoxNoTreeCanLayOut(asWritten);
        ReportAWidgetSayingTwoThings(asWritten);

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
                Said = said,
                Written = written,
            };
    }

    // A kind that says something about another widget is the only one a 'belongsTo' means anything to.
    // Answers whether it was reported, so the widget is dropped before its kind is asked about the rest.
    private bool ReportAKindThatIsAboutNoWidget(BoundDef def, int kind, List<ContentError> faults)
    {
        if (_types.TypeOf(kind)?.BelongsToAnotherWidget ?? false)
        {
            return false;
        }

        faults.Add(Fault(
            def.WhereOf(BelongsToField) ?? def.Where,
            def.Id,
            ContentErrorKind.FieldTheWidgetKindHasNot,
            $"A widget of kind '{_types.IdOfKind(kind)}' is about nothing but itself, so it is written "
                + $"with no '{BelongsToField}'."));
        return true;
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
