// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace SampleScreen.Presentation;

/// <summary>
/// Where the sample screen's content sits and the order a run loads it in, for each of the two ways the
/// sample starts: its base pack alone, and that pack with the data mod over it. The folders travel beside
/// whatever draws the screen, so every program that draws it finds the same packs under the same names.
/// </summary>
public static class SampleScreenPacks
{
    /// <summary>What the base pack calls itself, which is how a load order names it.</summary>
    public const string BasePackId = "samplescreen";

    /// <summary>What the data mod over it calls itself.</summary>
    public const string ModPackId = "samplescreen.mod";

    /// <summary>The screen of that pack a run opens on, which is the one this sample is about.</summary>
    public const string MainScreenId = "samplescreen:main";

    /// <summary>How tall the screen's text is laid out and drawn, in pixels.</summary>
    public const int PixelSize = 16;

    /// <summary>The word a command line asks for the base pack alone by.</summary>
    public const string BaseVariant = "base";

    /// <summary>The word it asks for the data mod on top of that pack by.</summary>
    public const string ModdedVariant = "modded";

    /// <summary>
    /// What the engine's own navigation keys call themselves. They ship as an ordinary data pack, so the
    /// sample names the folder in its load order and a mod or a player patches those keys like any other
    /// pack's (packs/economicon.ui/pack.json).
    /// </summary>
    public const string NavigationPackId = "economicon.ui";

    /// <summary>
    /// The font the screen's text is set in, which the base pack ships and a later pack may replace.
    /// </summary>
    public static NamespacedId Font => new("samplescreen:syncopate");

    /// <summary>The look the base pack declares, which a later pack patches the colours of.</summary>
    public static NamespacedId Theme => new("samplescreen:plain");

    /// <summary>Where the base pack sits inside a folder of the sample's packs.</summary>
    public static string BasePackIn(string content) => Path.Combine(content, "SampleScreenPack", "pack");

    /// <summary>Where the engine's navigation keys sit inside that same folder.</summary>
    public static string NavigationPackIn(string content) => Path.Combine(content, NavigationPackId);

    /// <summary>Where the data mod sits inside that same folder.</summary>
    public static string ModPackIn(string content) => Path.Combine(content, "SampleScreenModPack", "pack");

    /// <summary>
    /// The packs a run loads out of <paramref name="content"/>, in load order: the engine's navigation keys
    /// first, under everything, so the sample's own packs and a player's rebinding both land over them; then
    /// the base pack, and the data mod last of all for a modded run, so what the mod changes lands over it.
    /// </summary>
    /// <param name="modded">Whether the sample's own data mod loads over its base pack.</param>
    /// <param name="content">The folder the sample's own packs sit in.</param>
    /// <param name="mods">
    /// Pack folders the command line named, which load after the sample's own: the sample knows nothing of
    /// them, so a mod of anybody's reaches this screen by being named there and never by being written into
    /// the sample's own folders.
    /// </param>
    public static ImmutableArray<string> RootsFor(
        bool modded, string content, ImmutableArray<string> mods = default) =>
    [
        NavigationPackIn(content),
        BasePackIn(content),
        .. modded ? [ModPackIn(content)] : ImmutableArray<string>.Empty,
        .. mods.IsDefault ? ImmutableArray<string>.Empty : mods,
    ];

    /// <summary>The order a run loads those packs in, which is the order a player's own list would be in.</summary>
    public static ImmutableArray<string> LoadOrderFor(bool modded) =>
        modded
            ? [NavigationPackId, BasePackId, ModPackId]
            : [NavigationPackId, BasePackId];
}
