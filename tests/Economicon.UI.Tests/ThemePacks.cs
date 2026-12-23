// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Sim;

namespace Economicon.UI.Tests;

/// <summary>
/// Loads theme and style defs the way a game does: a folder pack opened through <see cref="PackSet.Open"/>,
/// the two def types registered as a module registers them, and the library's own stage attached to the
/// load. Nothing here reaches past the public loading path, so what a test loads is what a modder's pack gets.
/// </summary>
internal static class ThemePacks
{
    /// <summary>The pack ID the written packs of these tests use.</summary>
    internal const string Pack = "testpack.themes";

    /// <summary>The committed pack a game's own look stands in as, copied beside the tests.</summary>
    internal static ImmutableArray<string> CommittedPack =>
        [Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-themes-base")];

    /// <summary>Loads folder packs that are already on disk into <paramref name="themes"/>.</summary>
    internal static ContentLoad Loaded(ThemeLibrary themes, ImmutableArray<string> folders)
    {
        using var packs = PackSet.Open(folders);
        return Loaded(themes, packs);
    }

    /// <summary>
    /// Loads packs the caller holds open, for a test that reads the packs' own files too: resolving a
    /// theme's icons looks them up in the same packs the defs came from.
    /// </summary>
    internal static ContentLoad Loaded(ThemeLibrary themes, PackSet packs) =>
        ContentLoad.Of(packs, DefTypes(), new RuleValueCatalogue([]), themes.Load);

    /// <summary>
    /// Writes one def file per pack into <paramref name="folder"/> and opens them, left open for the caller
    /// to load and to look files up in. Every pack after the first depends on the first, as in
    /// <see cref="Written(ThemeLibrary, TestFolder, ValueTuple{string, string}[])"/>.
    /// </summary>
    internal static PackSet Open(TestFolder folder, params (string Pack, string Defs)[] packs) =>
        PackSet.Open(Folders(folder, packs));

    /// <summary>One pack of defs, written and opened.</summary>
    internal static PackSet Open(TestFolder folder, string defs) => Open(folder, (Pack, defs));

    /// <summary>
    /// Writes one def file per pack into <paramref name="folder"/> and loads them in the order given. Every
    /// pack after the first depends on the first, which is how a mod says it comes after what it patches.
    /// </summary>
    internal static ContentLoad Written(
        ThemeLibrary themes, TestFolder folder, params (string Pack, string Defs)[] packs) =>
        Loaded(themes, Folders(folder, packs));

    /// <summary>One pack of defs, written and loaded.</summary>
    internal static ContentLoad Written(ThemeLibrary themes, TestFolder folder, string defs) =>
        Written(themes, folder, (Pack, defs));

    /// <summary>The style of that ID among the ones the library published.</summary>
    internal static PackStyle Style(ThemeLibrary themes, string id) =>
        themes.Styles.Single(style => string.Equals(style.Id.ToString(), id, StringComparison.Ordinal));

    private static DefTypeRegistry DefTypes() => ModuleDefTypes.Of(new ThemeModule());

    private static ImmutableArray<string> Folders(TestFolder folder, (string Pack, string Defs)[] packs) =>
        packs
            .Select((each, at) => TestPacks.PackAt(
                folder, each.Pack, at == 0 ? null : packs[0].Pack, ("defs/themes.json", each.Defs)))
            .ToImmutableArray();
}
