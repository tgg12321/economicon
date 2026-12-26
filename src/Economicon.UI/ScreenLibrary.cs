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
    public ImmutableArray<PackScreen> Screens => Volatile.Read(ref _loaded)?.Screens ?? [];

    /// <summary>
    /// Opens <paramref name="screen"/> in <paramref name="tree"/>: every widget of it, under the widget that
    /// holds it, in the order the packs declared them. Whatever the tree was showing is closed first, so the
    /// tree holds this screen's widgets and nothing else and answers <see cref="WidgetTree.Screen"/> with its
    /// ID. <paramref name="face"/> is the font the screen's text is measured and drawn in, at
    /// <paramref name="pixelSize"/> logical pixels.
    ///
    /// <para>
    /// This is <see cref="Build"/> and <see cref="BuiltScreen.Bind"/> in one call, on one thread, which is the
    /// thread the view model belongs to: the frame's. Building thousands of widgets costs a frame milliseconds, so
    /// a game opening such a screen while it draws calls the two itself, the first of them off the frame thread.
    /// </para>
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

        // Refused before the tree is emptied, so a screen opened with the wrong bindings leaves the one on view,
        // and read once, so the screen that is checked is the screen that opens though a load publishes meanwhile.
        var loaded = Volatile.Read(ref _loaded);
        PublishedScreen(loaded, screen).ThrowIfTheBindingsAreOfAnotherViewModel(bindings);
        Built(loaded, tree, screen, face, pixelSize, kept: null).Bind(bindings);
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

    private static string ThePublishedScreens(Loaded? loaded) =>
        loaded is null || loaded.Screens.IsEmpty
            ? "none"
            : string.Join(", ", loaded.Screens.Select(screen => screen.Id.ToString()));

    private sealed record Loaded(ImmutableArray<PackScreen> Screens, ImmutableArray<PackWidget> Widgets);
}
