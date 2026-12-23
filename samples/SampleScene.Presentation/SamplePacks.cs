// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace SampleScene.Presentation;

/// <summary>
/// Where the sample's content sits and the order a run loads it in, for each of the two ways the sample
/// starts: its base packs alone, and those with the data mod over them. The folders travel beside whatever
/// draws the scene, because this is the project that ships them
/// (<c>SampleScene.Presentation.csproj</c>), so every program that draws the sample - its own, and the
/// engine's combined frame benchmark - finds the same packs under the same names.
/// </summary>
public static class SamplePacks
{
    /// <summary>What the base pack calls itself, which is how a load order names it.</summary>
    public const string BasePackId = "sample";

    /// <summary>What the pack holding the look of the scene calls itself.</summary>
    public const string SceneLookPackId = "sample.scene";

    /// <summary>What the data mod's own half calls itself.</summary>
    public const string DataModId = "sample.mod";

    /// <summary>What the half of the mod that changes the look of the scene calls itself.</summary>
    public const string SceneModId = "sample.scene.mod";

    /// <summary>
    /// Where the sample's base content sits: beside the program itself, never relative to the folder it was
    /// started from, so a run from anywhere finds the same packs.
    /// </summary>
    public static string BasePack => Path.Combine(AppContext.BaseDirectory, "samples", "SampleBasePack", "pack");

    /// <summary>
    /// The packs a run loads, in load order: the sample's own, then the one holding the look of the scene,
    /// which patches nothing of the first and only says how the ground under a figure is drawn. A modded run
    /// loads the sample's data mod last, so what it changes lands over both. The mod comes in two folders
    /// because the scene's look does: each half changes the defs and files of the pack beside it.
    /// </summary>
    public static ImmutableArray<string> RootsFor(bool modded) =>
        modded
            ? [BasePack, SceneLookPack, DataMod, SceneMod]
            : [BasePack, SceneLookPack];

    /// <summary>
    /// The order a run loads its packs in. Dependencies alone leave the mod and the look of the scene equal,
    /// and a run that asked for the mod wants what the mod replaces, so the mod is named last of all.
    /// </summary>
    public static ImmutableArray<string> LoadOrderFor(bool modded) =>
        modded
            ? [BasePackId, SceneLookPackId, DataModId, SceneModId]
            : [BasePackId, SceneLookPackId];

    private static string SceneLookPack => Path.Combine(AppContext.BaseDirectory, "samples", "SampleScenePack");

    private static string DataMod => Path.Combine(AppContext.BaseDirectory, "samples", "SampleDataMod", "pack");

    private static string SceneMod => Path.Combine(AppContext.BaseDirectory, "samples", "SampleSceneModPack");
}
