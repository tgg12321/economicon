// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

// Building a screen's widgets into a tree, which reads the load and nothing a frame changes, so any thread may.
public sealed partial class ScreenLibrary
{
    /// <summary>
    /// Builds every widget of <paramref name="screen"/> into <paramref name="tree"/> and leaves the screen one
    /// step from being shown: <see cref="BuiltScreen.Bind"/>, on the frame thread, binds the widgets, reads the
    /// view model and has the tree show the screen. Nothing here reads a view model or a wording, so a screen of
    /// thousands of widgets is built while frames that change both are drawn. Until it is bound the tree refuses
    /// to be laid out or drawn, because its widgets hold no values yet.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Any thread may call this, and several may at once, each with a tree of its own. While it runs nothing else
    /// may use <paramref name="tree"/>, so it is a tree no frame draws yet; nothing may register a widget kind in
    /// the <see cref="WidgetTypes"/> this library was made with or the tree's own; and no other thread may use
    /// <paramref name="face"/>, because one <see cref="IFontFace"/> may never be used from two threads at once
    /// and a kind may measure text as it makes its state. The engine's own kinds use the face only when they are
    /// laid out, so with those alone a frame may go on drawing in the same face.
    /// </para>
    /// <para>
    /// A <see cref="Load"/> may publish meanwhile: the screen is built whole from the load that was published
    /// when this was called, and is built again to show the new one, as an open screen is opened again. Hand the
    /// answer to the frame thread through something that publishes it (a volatile field, a queue, a task).
    /// </para>
    /// </remarks>
    /// <param name="tree">The tree the screen is built in, which this call empties first.</param>
    /// <param name="screen">The <c>pack:name</c> of the screen a load published.</param>
    /// <param name="face">The font the screen's text is measured and drawn in.</param>
    /// <param name="pixelSize">That font's size, in logical pixels.</param>
    /// <exception cref="ArgumentException">No load published a screen of that ID.</exception>
    public BuiltScreen Build(WidgetTree tree, NamespacedId screen, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(face);
        return Built(Volatile.Read(ref _loaded), tree, screen, face, pixelSize, kept: null);
    }

    // The same build, carrying what the widgets of the screen on view were keeping, which the bind puts back
    // into the widgets of the tree built here whose IDs are still there (ScreenReload).
    internal BuiltScreen BuildAgain(
        WidgetTree tree, NamespacedId screen, IFontFace face, int pixelSize, KeptWidgets kept) =>
        Built(Volatile.Read(ref _loaded), tree, screen, face, pixelSize, kept);

    private BuiltScreen Built(
        Loaded? loaded,
        WidgetTree tree,
        NamespacedId screen,
        IFontFace face,
        int pixelSize,
        KeptWidgets? kept)
    {
        var published = PublishedScreen(loaded, screen);

        tree.Clear();
        var widgets = loaded!.Widgets.Where(widget => widget.Screen.Equals(screen)).ToArray();
        var built = new BuiltScreen(tree, published, _types, widgets.Length, face, pixelSize, kept);
        tree.WaitToBeBound(built);
        AddTheWidgets(tree, widgets, built);
        return built;
    }

    private static PackScreen PublishedScreen(Loaded? loaded, NamespacedId screen) =>
        loaded?.Screens.FirstOrDefault(each => each.Id.Equals(screen))
        ?? throw new ArgumentException(
            $"No load published a screen of ID '{screen}'. Published: {ThePublishedScreens(loaded)}.",
            nameof(screen));

    // A parent's children must all be added together, because the tree keeps them in one span
    // (WidgetTree.Add), so the widgets are added holder by holder rather than branch by branch: the screen's
    // root first, then each widget already added in the order it was added. The screen's widgets are grouped
    // by their holder once rather than scanned again for each holder, so a screen of thousands of widgets
    // costs no more per widget to open than a small one (work/m5-layout-files/progress.md, T14).
    private static void AddTheWidgets(WidgetTree tree, PackWidget[] widgets, BuiltScreen built)
    {
        var (roots, held) = TheWidgetsByTheirHolder(widgets);
        var toFill = new Queue<(int Into, List<PackWidget> Widgets)>();
        toFill.Enqueue((WidgetTree.Root, roots));
        while (toFill.Count > 0)
        {
            var (into, children) = toFill.Dequeue();
            foreach (var widget in children)
            {
                var at = tree.Add(
                    into,
                    widget.Kind,
                    TheBox(widget.Written),
                    built.StateBuiltAheadFor(widget),
                    widget.Written.StyleClass,
                    widget.Id.ToString());
                built.Added(widget, at);
                if (held.TryGetValue(widget.Id, out var itsOwn))
                {
                    toFill.Enqueue((at, itsOwn));
                }
            }
        }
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
}
