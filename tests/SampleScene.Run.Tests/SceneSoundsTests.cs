// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Audio;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;
using SampleScene.Presentation;

namespace SampleScene.Run.Tests;

/// <summary>
/// The sample's sounds coming out of its packs, and a data-only mod reaching them (goal.md of engine-audio,
/// *Mods*): the sound pack ships the chime and the track, the mod pack ships a chime of its own at the same
/// path, adds a sound under its own name and patches the volume of the bus they play on. Every test renders
/// the mix to memory and reads the samples, so sound is checked here with no device and nobody listening.
/// </summary>
/// <remarks>
/// The expected samples are read from the committed WAVE files themselves and multiplied by the gain the
/// defs ask for, so a test states what the pack holds rather than leaning on the engine's own decoder for it.
/// </remarks>
internal sealed class SceneSoundsTests
{
    // How much of a block is compared: enough frames to be past the envelope's silent first sample and well
    // inside both files, which are 0.15 seconds each.
    private const int Frames = 64;

    // What the sound pack's chime def asks for, and what the mod pack patches the effects bus to. A sound's
    // own volume and its bus's multiply, so the modded gain is the two together.
    private const float ChimeVolume = 0.5f;
    private const float ModdedEffectsVolume = 0.25f;

    // What the mod pack's added bell def asks for: full volume, so the bus's own is all that is left in it.
    private const float BellVolume = 1;

    private static readonly NamespacedId Bell = new("sample.sound.mod:bell");

    [Test]
    public void PlayTheChime_WithTheScenesOwnPacksAlone_PlaysTheSoundPacksFileAtTheVolumeItsDefAsksFor()
    {
        using var packs = SampleSceneRun.OpenPacks(modded: false, Content, inModDevelopment: false);
        using var sounds = new SceneSounds(packs.Lookup);
        var load = Load(packs, sounds);

        sounds.PlayTheChime();

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(
                Mixed(sounds),
                Is.EqualTo(Expected("SampleSoundPack", "sample.sound", "chime.wav", ChimeVolume)).Within(1e-5f).AsCollection);
        });
    }

    [Test]
    public void PlayTheChime_WithTheDataModLoaded_PlaysTheModsFileUnderTheScenesOwnIdAtTheBusItTurnedDown()
    {
        using var packs = SampleSceneRun.OpenPacks(modded: true, Content, inModDevelopment: false);
        using var sounds = new SceneSounds(packs.Lookup);
        var load = Load(packs, sounds);

        sounds.PlayTheChime();

        var mixed = Mixed(sounds);
        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(
                mixed,
                Is.EqualTo(Expected(
                    "SampleSoundModPack", "sample.sound", "chime.wav", ChimeVolume * ModdedEffectsVolume))
                    .Within(1e-5f).AsCollection);

            // The same ID, so a load that read the scene pack's file instead would pass the test above and
            // fail here: the mod's file is what the original ID plays now.
            Assert.That(
                mixed,
                Is.Not.EqualTo(Expected(
                    "SampleSoundPack", "sample.sound", "chime.wav", ChimeVolume * ModdedEffectsVolume))
                    .Within(1e-5f).AsCollection);
        });
    }

    [Test]
    public void Play_ForTheSoundOnlyTheDataModAdds_IsPlayedWithTheModAndRefusedWithoutIt()
    {
        using var modded = SampleSceneRun.OpenPacks(modded: true, Content, inModDevelopment: false);
        var withTheMod = new Mixer(SceneSounds.Voices);
        var added = SoundsOf(modded, withTheMod);
        using var plain = SampleSceneRun.OpenPacks(modded: false, Content, inModDevelopment: false);
        var withoutIt = new Mixer(SceneSounds.Voices);
        var nothingAdded = SoundsOf(plain, withoutIt);

        var played = added.Play(Bell);
        var refused = nothingAdded.Play(Bell);

        var block = new float[Frames * Mixer.Channels];
        withTheMod.Render(block);
        Assert.Multiple(() =>
        {
            Assert.That(played.Exists, Is.True, "the mod's own sound did not play");
            Assert.That(
                block,
                Is.EqualTo(Expected(
                    "SampleSoundModPack", "sample.sound.mod", "bell.wav", BellVolume * ModdedEffectsVolume))
                    .Within(1e-5f).AsCollection);
            Assert.That(refused.Exists, Is.False, "a load without the mod knows the mod's own sound");
            Assert.That(withoutIt.RefusalAt(0).Cause, Is.EqualTo(SoundRefused.UnknownSound));
        });
    }

    // Where the packs sit beside these binaries, which is where the program itself looks for them.
    private static string Content => SampleSceneRun.BesideTheProgram;

    // The engine's own sounds reader over a pack set, loaded: the public path a code mod takes to a sound no
    // code names, which is how the sound this mod adds is reached at all.
    private static PackSounds SoundsOf(PackSet packs, Mixer mixer)
    {
        var sounds = new PackSounds(packs.Lookup, mixer);
        var modules = SampleSceneRun.TheModulesItsPacksAreReadWith(inModDevelopment: false);
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules), sounds.Load);
        Assert.That(load.Ok, Is.True, Faults(load));
        return sounds;
    }

    private static ContentLoad Load(PackSet packs, SceneSounds sounds)
    {
        var modules = SampleSceneRun.TheModulesItsPacksAreReadWith(inModDevelopment: false);
        return ContentLoad.Of(
            packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules), sounds.Load);
    }

    private static float[] Mixed(SceneSounds sounds)
    {
        var block = new float[Frames * Mixer.Channels];
        sounds.Mixer.Render(block);
        return block;
    }

    // The samples a committed stereo 16-bit WAVE file holds, scaled by the gain the defs ask for. The header
    // of a file this repository wrote is the canonical 44 bytes, which is why the data starts there.
    private static float[] Expected(string pack, string folder, string file, float gain)
    {
        const int HeaderBytes = 44;
        var bytes = File.ReadAllBytes(Path.Combine(Content, pack, "audio", folder, file));
        var samples = new float[Frames * Mixer.Channels];
        for (var at = 0; at < samples.Length; at++)
        {
            samples[at] = BitConverter.ToInt16(bytes, HeaderBytes + (at * 2)) / 32768f * gain;
        }

        return samples;
    }

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(error => error.Message));
}
