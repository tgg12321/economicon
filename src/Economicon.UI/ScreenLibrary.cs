// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// One content load's screens: the screen and widget defs its packs wrote, checked, and the widget tree each
/// screen builds. A screen is one def and every widget of it another that names it, so a mod reaches a widget
/// nested any number of levels down by its ID (work/m5-layout-files/progress.md, the T1 decision). Register
/// the two def types in a module and pass <see cref="Load"/> to <c>ContentLoad.Of</c>; nothing here runs on a
/// frame.
/// </summary>
public sealed partial class ScreenLibrary
{
    private readonly WidgetTypes _types;
    private readonly ViewModelTypes _views;
    private Loaded? _loaded;

    /// <summary>
    /// A library reading the screens of a game whose widget kinds are <paramref name="types"/> and whose view
    /// models are <paramref name="views"/>: the engine's own kinds and whatever a mod's code registered beside
    /// them, which is what a layout file's <c>kind</c> is checked against, and the view models a screen's
    /// <c>view</c> and its widgets' bindings are checked against.
    /// </summary>
    public ScreenLibrary(WidgetTypes types, ViewModelTypes views)
    {
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(views);
        _types = types;
        _views = views;
    }

    /// <summary>
    /// The widget kinds this library reads its screens against. A tree a screen of this library is opened
    /// into has to be built over these: a widget carries the kind its load resolved here, and a tree whose
    /// own kinds are another registry's would read that number as another kind or as none
    /// (<see cref="WidgetTree(WidgetTypes)"/>).
    /// </summary>
    public WidgetTypes Types => _types;

    /// <summary>Register <see cref="ScreenDef"/> under this ID with the host's generated JSON metadata.</summary>
    public static NamespacedId ScreenDefType => new("engine:screen");

    /// <summary>Register <see cref="WidgetDef"/> under this ID with the host's generated JSON metadata.</summary>
    public static NamespacedId WidgetDefType => new("engine:widget");

    /// <summary>Register <see cref="ViewDef"/> under this ID with the host's generated JSON metadata.</summary>
    public static NamespacedId ViewDefType => new("engine:view");

    /// <summary>
    /// The screens the last load published, by ID, so a tool can list every screen a pack set brings. Empty
    /// until a load without faults has run.
    /// </summary>
    public ImmutableArray<PackScreen> Screens => _loaded?.Screens ?? [];

    /// <summary>
    /// Opens <paramref name="screen"/> in <paramref name="tree"/>: every widget of it, under the widget that
    /// holds it, in the order the packs declared them. Whatever the tree was showing is closed first, so the
    /// tree holds this screen's widgets and nothing else and answers <see cref="WidgetTree.Screen"/> with its
    /// ID. <paramref name="face"/> is the font the screen's text is measured and drawn in, at
    /// <paramref name="pixelSize"/> logical pixels.
    /// </summary>
    /// <param name="tree">The tree the screen opens in, which this call empties first.</param>
    /// <param name="screen">The <c>pack:name</c> of the screen a load published.</param>
    /// <param name="face">The font the screen's text is measured and drawn in.</param>
    /// <param name="pixelSize">That font's size, in logical pixels.</param>
    /// <param name="bindings">
    /// What the screen's widgets are bound through, of the view model the screen's file names, or null for a
    /// screen that names none.
    /// </param>
    /// <exception cref="ArgumentException">
    /// No load published a screen of that ID, or the bindings are of another view model than the one the
    /// screen names.
    /// </exception>
    public void Open(
        WidgetTree tree,
        NamespacedId screen,
        IFontFace face,
        int pixelSize,
        ScreenBindings? bindings = null)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(face);
        var loaded = _loaded;
        if (loaded?.Screens.FirstOrDefault(each => each.Id.Equals(screen)) is not { } published)
        {
            throw new ArgumentException(
                $"No load published a screen of ID '{screen}'. Published: {ThePublishedScreens(loaded)}.",
                nameof(screen));
        }

        ThrowIfTheBindingsAreOfAnotherViewModel(published, bindings);

        tree.Clear();
        var widgets = loaded.Widgets.Where(widget => widget.Screen.Equals(screen)).ToArray();
        var added = AddTheWidgets(tree, widgets, face, pixelSize, bindings);

        // The widget a tooltip is about may be declared after the tooltip itself, so every widget is in the
        // tree before any of them is told what it is about.
        foreach (var widget in widgets)
        {
            if (widget.BelongsTo is { } about)
            {
                _types.TypeOf(widget.Kind)?.BelongsTo(tree, added[widget.Id], added[about]);
            }
        }

        tree.NowShowing(screen);
    }

    /// <summary>
    /// Closes <paramref name="screen"/> in <paramref name="tree"/>, leaving it holding none of that screen's
    /// widgets. Only the screen the tree is showing can be closed: a game closing a screen that is no longer
    /// the one on view hears about it rather than emptying a tree showing something else.
    /// </summary>
    /// <param name="tree">The tree the screen is open in.</param>
    /// <param name="screen">The <c>pack:name</c> of the screen the tree is showing.</param>
    /// <exception cref="ArgumentException">The tree is showing another screen, or none.</exception>
    public static void Close(WidgetTree tree, NamespacedId screen)
    {
        ArgumentNullException.ThrowIfNull(tree);
        if (tree.Screen != screen)
        {
            throw new ArgumentException(
                $"Screen '{screen}' cannot be closed in a tree showing "
                + $"'{tree.Screen?.ToString() ?? "none"}'.",
                nameof(screen));
        }

        tree.Clear();
    }

    // A parent's children must all be added together, because the tree keeps them in one span
    // (WidgetTree.Add), so the widgets are added holder by holder rather than branch by branch: the screen's
    // root first, then each widget already added in the order it was added. The screen's widgets are grouped
    // by their holder once rather than scanned again for each holder, so a screen of thousands of widgets
    // costs no more per widget to open than a small one (work/m5-layout-files/progress.md, T14). Answers
    // where each of them went.
    private Dictionary<NamespacedId, int> AddTheWidgets(
        WidgetTree tree,
        PackWidget[] widgets,
        IFontFace face,
        int pixelSize,
        ScreenBindings? bindings)
    {
        var added = new Dictionary<NamespacedId, int>(widgets.Length);
        var (roots, held) = TheWidgetsByTheirHolder(widgets);
        var toFill = new Queue<(int Into, List<PackWidget> Widgets)>();
        toFill.Enqueue((WidgetTree.Root, roots));
        while (toFill.Count > 0)
        {
            var (into, children) = toFill.Dequeue();
            foreach (var widget in children)
            {
                var type = _types.TypeOf(widget.Kind);
                var binding = new WidgetBinding
                {
                    Screen = bindings,
                    Shown = widget.Written.Binding,
                    Given = widget.Written.Command,
                    Said = widget.Said,
                };
                var at = tree.Add(
                    into,
                    widget.Kind,
                    TheBox(widget.Written),
                    type?.StateFrom(widget.Written, binding, face, pixelSize),
                    widget.Written.StyleClass,
                    widget.Id.ToString());
                added[widget.Id] = at;
                type?.Bind(tree, at, binding);
                if (held.TryGetValue(widget.Id, out var itsOwn))
                {
                    toFill.Enqueue((at, itsOwn));
                }
            }
        }

        return added;
    }

    // The screen's own root widgets, which no widget holds, and every other widget under the widget that
    // holds it, each group in the order the packs declared them.
    private static (List<PackWidget> Roots, Dictionary<NamespacedId, List<PackWidget>> Held)
        TheWidgetsByTheirHolder(PackWidget[] widgets)
    {
        var roots = new List<PackWidget>();
        var held = new Dictionary<NamespacedId, List<PackWidget>>();
        foreach (var widget in widgets)
        {
            if (widget.Holder is not { } holder)
            {
                roots.Add(widget);
                continue;
            }

            if (!held.TryGetValue(holder, out var its))
            {
                its = [];
                held[holder] = its;
            }

            its.Add(widget);
        }

        return (roots, held);
    }

    // The box the file asked for, checked as the screen was loaded: a width or a height nothing wrote is a
    // widget asking for none of its own, which is what a zero of WidgetLayout means.
    private static WidgetLayout TheBox(WidgetDef written) =>
        new()
        {
            Width = (int)(written.Width?.Pixels ?? 0),
            Height = (int)(written.Height?.Pixels ?? 0),
        };

    // A screen's widgets were checked against the view model its file names, so building it against another,
    // or against none at all, would leave names nothing checked: a game wiring the wrong view model to a
    // screen, or none to a screen written against one, hears about it here rather than when a widget it never
    // checked turns out to bind nothing. A load that knew the view model only from what a pack declared
    // (ViewDef) checked the names against that, and still has no value of it to bind.
    private static void ThrowIfTheBindingsAreOfAnotherViewModel(PackScreen screen, ScreenBindings? bindings)
    {
        if (screen.View is null ? bindings is null : screen.View == bindings?.View)
        {
            return;
        }

        throw new ArgumentException(
            $"Screen '{screen.Id}' is written against view model "
            + $"'{screen.View?.ToString() ?? "none"}', and these bindings are of "
            + $"'{bindings?.View.ToString() ?? "none"}'.",
            nameof(bindings));
    }

    private static string ThePublishedScreens(Loaded? loaded) =>
        loaded is null || loaded.Screens.IsEmpty
            ? "none"
            : string.Join(", ", loaded.Screens.Select(screen => screen.Id.ToString()));

    private sealed record Loaded(ImmutableArray<PackScreen> Screens, ImmutableArray<PackWidget> Widgets);
}
