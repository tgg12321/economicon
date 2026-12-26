// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.UI.Tests;

/// <summary>
/// Loads screen and widget defs the way a game does: folder packs opened through <see cref="PackSet.Open"/>,
/// the two def types registered as a module registers them, and the library's own stage attached to the load.
/// Nothing here reaches past the public loading path, so what a test loads is what a modder's pack gets.
/// </summary>
internal static class ScreenPacks
{
    /// <summary>The pack ID the written packs of these tests use.</summary>
    internal const string Pack = "testpack.screens";

    /// <summary>The pack ID a mod patching <see cref="Pack"/>'s screens uses.</summary>
    internal const string Mod = "testpack.screen-mod";

    /// <summary>The ID the view model these tests bind against is registered under.</summary>
    internal const string View = "testpack.screens:warmth";

    /// <summary>
    /// The view models a game registered, as a screen's <c>view</c> and its widgets' bindings are checked
    /// against: the one view model with a bound property of every kind and two commands.
    /// </summary>
    internal static ViewModelTypes Views() => Views(View);

    /// <summary>
    /// The same one view model registered under another ID, for a pack set that names its view model
    /// something else (<see cref="LayoutPacks"/>).
    /// </summary>
    internal static ViewModelTypes Views(string view)
    {
        var views = new ViewModelTypes();
        views.Register(
            new NamespacedId("testpack.screens:screens"),
            ViewModelType.Of<WarmthView>(new NamespacedId(view)));
        return views;
    }

    /// <summary>
    /// Writes one def file per pack into <paramref name="folder"/> and loads them in the order given. Every
    /// pack after the first depends on the first, which is how a mod says it comes after what it patches.
    /// </summary>
    internal static ContentLoad Written(
        ScreenLibrary screens, TestFolder folder, params (string Pack, string Defs)[] packs)
    {
        using var opened = PackSet.Open(Folders(folder, packs));
        return ContentLoad.Of(opened, DefTypes(), new RuleValueCatalogue([]), screens.Load);
    }

    /// <summary>One pack of defs, written and loaded.</summary>
    internal static ContentLoad Written(ScreenLibrary screens, TestFolder folder, string defs) =>
        Written(screens, folder, (Pack, defs));

    /// <summary>
    /// Writes one pack holding both the screens and the look and wording they name, and loads the three
    /// libraries' stages over it in the order a game's host attaches them: a style class and a text ID a
    /// layout writes are checked against the style and wording defs of the same load. The pack ID is the
    /// last word for a test whose defs are namespaced otherwise, as the documentation's own example is
    /// (<see cref="DocumentedPanelTests"/>).
    /// </summary>
    internal static ContentLoad WrittenWithTheLook(
        ScreenLibrary screens,
        ThemeLibrary themes,
        TextLibrary texts,
        TestFolder folder,
        string screenDefs,
        string lookDefs,
        string pack = Pack)
    {
        ArgumentNullException.ThrowIfNull(screens);
        ArgumentNullException.ThrowIfNull(themes);
        ArgumentNullException.ThrowIfNull(texts);
        using var opened = PackSet.Open(
            [TestPacks.PackAt(
                folder, pack, null, ("defs/screens.json", screenDefs), ("defs/look.json", lookDefs))]);
        return ContentLoad.Of(
            opened, DefTypes(), new RuleValueCatalogue([]), themes.Load, texts.Load, screens.Load);
    }

    private static DefTypeRegistry DefTypes() =>
        ModuleDefTypes.Of(new ScreenModule(), new ThemeModule());

    private static ImmutableArray<string> Folders(TestFolder folder, (string Pack, string Defs)[] packs) =>
        [.. packs.Select((each, at) => TestPacks.PackAt(
            folder, each.Pack, at == 0 ? null : packs[0].Pack, ("defs/screens.json", each.Defs)))];
}
