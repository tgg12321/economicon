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
    /// <summary>What the engine's own audio pack calls itself, which holds the volume buses.</summary>
    public const string EngineAudioPackId = "economicon.audio";

    /// <summary>What the pack holding the scene's sounds calls itself.</summary>
    public const string SoundPackId = "sample.sound";

    /// <summary>What the part of the mod that changes those sounds calls itself.</summary>
    public const string SoundModId = "sample.sound.mod";

    /// <summary>What the base pack calls itself, which is how a load order names it.</summary>
    public const string BasePackId = "sample";

    /// <summary>What the pack holding the look of the scene calls itself.</summary>
    public const string SceneLookPackId = "sample.scene";

    /// <summary>What the data mod's own half calls itself.</summary>
    public const string DataModId = "sample.mod";

    /// <summary>What the half of the mod that changes the look of the scene calls itself.</summary>
    public const string SceneModId = "sample.scene.mod";

    /// <summary>
    /// What the half of the mod that patches the engine's own development tools calls itself. Only a run in
    /// mod-development mode reads the tools' pack, so only such a run loads this half: without it there
    /// would be no widget of theirs to patch.
    /// </summary>
    public const string ToolsModId = "sample.tools.mod";

    /// <summary>
    /// Where the sample's content sits: beside the program itself, never relative to the folder it was
    /// started from, so a run from anywhere finds the same packs.
    /// </summary>
    public static string BesideTheProgram => Path.Combine(AppContext.BaseDirectory, "samples");

    /// <summary>Where the sample's base content sits inside a folder of its packs.</summary>
    public static string BasePackIn(string content) => Path.Combine(content, "SampleBasePack", "pack");

    /// <summary>
    /// Where the half of the mod that patches the development tools sits, which a run adds to its load
    /// order after the tools' own pack. It is the pack a modder edits while the sample runs
    /// (work/m5-mod-dev-mode/goal.md, <i>Moddability</i>).
    /// </summary>
    public static string ToolsModIn(string content) => Path.Combine(content, "SampleToolsModPack");

    /// <summary>
    /// The packs a run loads out of <paramref name="content"/>, in load order: the engine's own audio pack,
    /// which holds the volume buses the scene's sounds play on, the pack holding those sounds, then the
    /// sample's own, then the one holding the look of the scene, which patches nothing of the first and only
    /// says how the ground under a figure is drawn. A modded run loads the sample's data mod last, so what it
    /// changes lands over all of them. The mod comes in three folders because the scene's own content does:
    /// each part changes the defs and files of the pack beside it.
    /// </summary>
    public static ImmutableArray<string> RootsFor(bool modded, string content)
    {
        var engineAudio = Path.Combine(content, EngineAudioPackId);
        var sound = Path.Combine(content, "SampleSoundPack");
        var sceneLook = Path.Combine(content, "SampleScenePack");
        return modded
            ? [
                engineAudio, sound, BasePackIn(content), sceneLook,
                Path.Combine(content, "SampleDataMod", "pack"), Path.Combine(content, "SampleSceneModPack"),
                Path.Combine(content, "SampleSoundModPack"),
            ]
            : [engineAudio, sound, BasePackIn(content), sceneLook];
    }

    /// <summary>
    /// The order a run loads its packs in. Dependencies alone leave the mod and the look of the scene equal,
    /// and a run that asked for the mod wants what the mod replaces, so the mod is named last of all.
    /// </summary>
    public static ImmutableArray<string> LoadOrderFor(bool modded) =>
        modded
            ? [EngineAudioPackId, SoundPackId, BasePackId, SceneLookPackId, DataModId, SceneModId, SoundModId]
            : [EngineAudioPackId, SoundPackId, BasePackId, SceneLookPackId];
}
