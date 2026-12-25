// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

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

    /// <summary>The word a command line asks for the base pack alone by.</summary>
    public const string BaseVariant = "base";

    /// <summary>The word it asks for the data mod on top of that pack by.</summary>
    public const string ModdedVariant = "modded";

    /// <summary>Where the base pack sits inside a folder of the sample's packs.</summary>
    public static string BasePackIn(string content) => Path.Combine(content, "SampleScreenPack", "pack");

    /// <summary>Where the data mod sits inside that same folder.</summary>
    public static string ModPackIn(string content) => Path.Combine(content, "SampleScreenModPack", "pack");

    /// <summary>
    /// The packs a run loads out of <paramref name="content"/>, in load order: the base pack, and the data
    /// mod last of all for a modded run, so what the mod changes lands over it.
    /// </summary>
    public static ImmutableArray<string> RootsFor(bool modded, string content) =>
        modded ? [BasePackIn(content), ModPackIn(content)] : [BasePackIn(content)];

    /// <summary>The order a run loads those packs in, which is the order a player's own list would be in.</summary>
    public static ImmutableArray<string> LoadOrderFor(bool modded) =>
        modded ? [BasePackId, ModPackId] : [BasePackId];
}
