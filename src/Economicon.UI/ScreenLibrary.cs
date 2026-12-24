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
    private Loaded? _loaded;

    /// <summary>
    /// A library reading the screens of a game whose widget kinds are <paramref name="types"/>: the engine's
    /// own and whatever a mod's code registered beside them, which is what a layout file's <c>kind</c> is
    /// checked against.
    /// </summary>
    public ScreenLibrary(WidgetTypes types)
    {
        ArgumentNullException.ThrowIfNull(types);
        _types = types;
    }

    /// <summary>Register <see cref="ScreenDef"/> under this ID with the host's generated JSON metadata.</summary>
    public static NamespacedId ScreenDefType => new("engine:screen");

    /// <summary>Register <see cref="WidgetDef"/> under this ID with the host's generated JSON metadata.</summary>
    public static NamespacedId WidgetDefType => new("engine:widget");

    /// <summary>
    /// The screens the last load published, by ID, so a tool can list every screen a pack set brings. Empty
    /// until a load without faults has run.
    /// </summary>
    public ImmutableArray<PackScreen> Screens => _loaded?.Screens ?? [];

    /// <summary>
    /// Builds <paramref name="screen"/> into <paramref name="tree"/>: every widget of it, under the widget
    /// that holds it, in the order the packs declared them. The tree keeps whatever was in it; a screen is
    /// built into one the caller emptied. <paramref name="face"/> is the font the screen's text is measured
    /// and drawn in, at <paramref name="pixelSize"/> logical pixels.
    /// </summary>
    /// <exception cref="ArgumentException">No load published a screen of that ID.</exception>
    public void Build(WidgetTree tree, NamespacedId screen, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(face);
        var loaded = _loaded;
        if (loaded is null || !loaded.Screens.Any(published => published.Id.Equals(screen)))
        {
            throw new ArgumentException(
                $"No load published a screen of ID '{screen}'. Published: {ThePublishedScreens(loaded)}.",
                nameof(screen));
        }

        var widgets = loaded.Widgets.Where(widget => widget.Screen.Equals(screen)).ToArray();

        // A parent's children must all be added together, because the tree keeps them in one span
        // (WidgetTree.Add), so the widgets are added holder by holder rather than branch by branch: the
        // screen's root first, then each widget already added in the order it was added.
        var added = new Dictionary<NamespacedId, int>(widgets.Length);
        var toFill = new Queue<NamespacedId?>();
        toFill.Enqueue(null);
        while (toFill.Count > 0)
        {
            var holder = toFill.Dequeue();
            var into = holder is { } held ? added[held] : WidgetTree.Root;
            foreach (var widget in widgets)
            {
                if (!Nullable.Equals(widget.Holder, holder))
                {
                    continue;
                }

                var type = _types.TypeOf(widget.Kind);
                added[widget.Id] = tree.Add(
                    into, widget.Kind, default, type?.StateFrom(widget.Written, face, pixelSize));
                toFill.Enqueue(widget.Id);
            }
        }
    }

    private static string ThePublishedScreens(Loaded? loaded) =>
        loaded is null || loaded.Screens.IsEmpty
            ? "none"
            : string.Join(", ", loaded.Screens.Select(screen => screen.Id.ToString()));

    private sealed record Loaded(ImmutableArray<PackScreen> Screens, ImmutableArray<PackWidget> Widgets);
}
