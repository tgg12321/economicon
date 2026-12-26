// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.UI.Tests;

/// <summary>
/// Where the layout packs committed under <c>testmods/packs</c> sit once the build has copied them, and the
/// load that reads them: folders opened through <see cref="PackSet.Open"/> and nothing else, so what these
/// tests see is what a modder's own pack of screens would get. The pack standing in for a game's own screens
/// is one source among the others, and each folder is named nothing like the ID it declares.
/// </summary>
internal static class LayoutPacks
{
    /// <summary>The pack standing in for a game's own screens, which the mods beside it change.</summary>
    internal const string Game = "testpack.floor";

    /// <summary>The data-only mod that moves, patches, removes and adds over the game's screens.</summary>
    internal const string Mod = "testpack.floor-mod";

    /// <summary>A second data-only mod patching the same widget, loading after <see cref="Mod"/>.</summary>
    internal const string LaterMod = "testpack.floor-later";

    /// <summary>The mod whose operation clashes with <see cref="Mod"/>'s on the same screen.</summary>
    internal const string ClashingMod = "testpack.floor-clash";

    /// <summary>The mod that breaks the game's screen by moving a widget under one that is not there.</summary>
    internal const string BrokenMod = "testpack.floor-broken";

    /// <summary>The screen the game's own pack declares, which the mods change.</summary>
    internal const string Screen = "testpack.floor:ledger";

    /// <summary>The screen <see cref="Mod"/> adds of its own, over the game's view model.</summary>
    internal const string AddedScreen = "testpack.floor-mod:summary";

    /// <summary>The view model the game's screen and the mod's added screen are both bound to.</summary>
    internal const string View = "testpack.floor:warmth";

    /// <summary>The widget <see cref="Mod"/> removes and <see cref="ClashingMod"/> patches.</summary>
    internal const string Footer = "testpack.floor:footer";

    /// <summary>The one def file each of these packs writes its screens in.</summary>
    internal const string Defs = "defs/screens.json";

    /// <summary>What <see cref="Mod"/> patches the heading's text to.</summary>
    internal const string TheModsHeading = "The warm floor";

    /// <summary>What <see cref="LaterMod"/> patches it to, loading after the mod.</summary>
    internal const string TheLaterModsHeading = "The hot floor";

    /// <summary>The text of the widget <see cref="Mod"/> removes, which no modded tree holds.</summary>
    internal const string TheRemovedWidgetsText = "Nothing yet";

    // Where each pack was committed: the build copies them beside the tests under those folder names, so a
    // load reads the same bytes on every machine from a path no checkout layout decides.
    private static readonly ImmutableDictionary<string, string> FolderNames =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Game] = "testpack-layout-base",
            [Mod] = "testpack-layout-mod",
            [LaterMod] = "testpack-layout-later-mod",
            [ClashingMod] = "testpack-layout-clashing-mod",
            [BrokenMod] = "testpack-layout-broken-mod",
        }.ToImmutableDictionary(StringComparer.Ordinal);

    /// <summary>A library of the engine's widget kinds and the view model these screens bind to.</summary>
    internal static ScreenLibrary Library() => new(new WidgetTypes(), ScreenPacks.Views(View));

    /// <summary>
    /// The committed packs named, opened and loaded in dependency order with the library's own stage
    /// attached, exactly as a game loads a player's mods.
    /// </summary>
    internal static ContentLoad Load(ScreenLibrary screens, params string[] packs)
    {
        using var opened = PackSet.Open([.. packs.Select(FolderOf)]);
        return ContentLoad.Of(
            opened, ModuleDefTypes.Of(new ScreenModule()), new RuleValueCatalogue([]), screens.Load);
    }

    /// <summary>The bindings the game's view model is opened through.</summary>
    internal static ScreenBindings Bound(WarmthView view) =>
        ScreenBindings.Of(
            ViewModelType.Of<WarmthView>(new NamespacedId(View)),
            new BoundValues<WarmthView>(view),
            text: view.Text,
            truth: view.Truth,
            gives: view.Give);

    private static string FolderOf(string pack) =>
        Path.Combine(AppContext.BaseDirectory, "testpacks", FolderNames[pack]);
}
