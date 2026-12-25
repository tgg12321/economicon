// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>
/// What the mixer says about itself without anybody listening: every voice in play with the sound it is
/// playing, and every sound it turned away with the reason (work/engine-audio/progress.md, T4). The JSON
/// these read back as is AudioStateJsonTests.
/// </summary>
internal sealed class PlayingSoundTests
{
    private const int VoiceLimit = 4;

    private const float FullVolume = 1f;
    private const float OwnPitch = 1f;
    private const bool Once = false;
    private const bool Looping = true;

    private static Bus OnNoBus => default;

    private static NamespacedId Thunder => new("base:thunder");

    private static NamespacedId Rain => new("base:rain");

    // One stereo frame, which is all these tests need: nothing here renders.
    private static readonly float[] OneFrame = [0.25f, 0.25f];

    [Test]
    public void PlayingAt_ForASoundPlaying_GivesItsIdBusVolumePitchAndLooping()
    {
        var mixer = new Mixer(VoiceLimit);
        var bus = TheEffectsBus(mixer);
        var voice = mixer.Play(SoundNamed(Thunder), bus, volume: 0.5f, pitch: 2f, Looping);

        var playing = mixer.PlayingAt(0);

        Assert.Multiple(() =>
        {
            Assert.That(playing.Voice, Is.EqualTo(voice));
            Assert.That(playing.Sound, Is.EqualTo(Thunder));
            Assert.That(playing.Bus, Is.EqualTo(bus));
            Assert.That(playing.Volume, Is.EqualTo(0.5f));
            Assert.That(playing.Pitch, Is.EqualTo(2f));
            Assert.That(playing.Loops, Is.True);
        });
    }

    [Test]
    public void PlayingAt_AfterAVoiceWasChanged_GivesWhatItIsPlayingAtNow()
    {
        var mixer = new Mixer(VoiceLimit);
        var voice = mixer.Play(SoundNamed(Thunder), OnNoBus, FullVolume, OwnPitch, Once);

        mixer.SetVolume(voice, 0.25f);
        mixer.SetPitch(voice, 0.5f);

        Assert.Multiple(() =>
        {
            Assert.That(mixer.PlayingAt(0).Volume, Is.EqualTo(0.25f));
            Assert.That(mixer.PlayingAt(0).Pitch, Is.EqualTo(0.5f));
        });
    }

    [Test]
    public void PlayingAt_PastTheVoicesInPlay_IsRefused()
    {
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(SoundNamed(Thunder), OnNoBus, FullVolume, OwnPitch, Once);

        Assert.Multiple(() =>
        {
            Assert.That(() => mixer.PlayingAt(1), Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => mixer.PlayingAt(-1), Throws.TypeOf<ArgumentOutOfRangeException>());
        });
    }

    [Test]
    public void Refusals_OfAMixerNothingWasRefusedBy_AreNone()
    {
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(SoundNamed(Thunder), OnNoBus, FullVolume, OwnPitch, Once);

        Assert.Multiple(() =>
        {
            Assert.That(mixer.Refusals, Is.Zero);
            Assert.That(mixer.RefusalsHeld, Is.Zero);
        });
    }

    [Test]
    public void Play_PastTheVoiceLimit_RefusesTheSoundThatGaveWay()
    {
        var mixer = new Mixer(1);
        mixer.Play(SoundNamed(Thunder), OnNoBus, FullVolume, OwnPitch, Looping);

        mixer.Play(SoundNamed(Rain), OnNoBus, FullVolume, OwnPitch, Looping);

        var refusal = mixer.RefusalAt(0);
        Assert.Multiple(() =>
        {
            Assert.That(mixer.Refusals, Is.EqualTo(1));
            Assert.That(refusal.Cause, Is.EqualTo(SoundRefused.VoiceLimit));
            Assert.That(refusal.Sound, Is.EqualTo(Thunder), "the voice the limit turned away, not the new one");
            Assert.That(refusal.Reason, Does.Contain("1"), "the limit it ran into");
        });
    }

    [Test]
    public void Play_WithinTheVoiceLimit_RefusesNothing()
    {
        var mixer = new Mixer(VoiceLimit);

        mixer.Play(SoundNamed(Thunder), OnNoBus, FullVolume, OwnPitch, Looping);
        mixer.Play(SoundNamed(Rain), OnNoBus, FullVolume, OwnPitch, Looping);

        Assert.That(mixer.Refusals, Is.Zero);
    }

    [Test]
    public void RefusalAt_PastWhatIsStillHeld_IsRefused()
    {
        var mixer = new Mixer(VoiceLimit);

        Assert.Multiple(() =>
        {
            Assert.That(() => mixer.RefusalAt(0), Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => mixer.RefusalAt(-1), Throws.TypeOf<ArgumentOutOfRangeException>());
        });
    }

    [Test]
    public void Refusals_PastWhatTheMixerHolds_CountsThemAllAndKeepsTheLatest()
    {
        var mixer = new Mixer(1);
        var refusals = Mixer.RefusalsRemembered + 2;

        // Every play but the first turns the one before it away, so the mixer refuses one less than it played.
        for (var played = 0; played <= refusals; played++)
        {
            mixer.Play(SoundNamed(played == refusals ? Rain : Thunder), OnNoBus, FullVolume, OwnPitch, Looping);
        }

        Assert.Multiple(() =>
        {
            Assert.That(mixer.Refusals, Is.EqualTo(refusals));
            Assert.That(mixer.RefusalsHeld, Is.EqualTo(Mixer.RefusalsRemembered));
            Assert.That(mixer.OldestRefusalHeld, Is.EqualTo(refusals - Mixer.RefusalsRemembered));
            Assert.That(
                mixer.RefusalAt(Mixer.RefusalsRemembered - 1).Sound,
                Is.EqualTo(Thunder),
                "the latest refusal is the voice the last play turned away");
        });
    }

    // The engine's own effects bus, loaded into the mixer out of the pack the engine ships, so a voice has a
    // real bus to read back rather than no bus at all.
    private static Bus TheEffectsBus(Mixer mixer)
    {
        using var packs = PackSet.Open([AudioPacks.TheEnginesOwn]);
        var load = ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(new SoundModule()),
            new RuleValueCatalogue([]),
            new PackSounds(packs.Lookup, mixer).Load);

        Assert.That(load.Ok, Is.True);
        return mixer.Buses.Find(Buses.DefaultBus);
    }

    private static Sound SoundNamed(NamespacedId id) => new(OneFrame, Mixer.SampleRate) { Id = id };
}
