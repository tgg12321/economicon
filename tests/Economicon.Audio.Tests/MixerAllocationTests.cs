// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>
/// What mixing a block of samples costs the heap: the mix is asked for again and again while the game runs,
/// and a collection in the middle of it is a gap the player hears (goal.md, *Performance*: 0 bytes per frame
/// with 64 sounds and a music track playing).
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class MixerAllocationTests
{
    // The 64 sounds and the music track of the goal's budget, all playing at once.
    private const int Sounds = 64;
    private const int MusicTracks = 1;
    private const int Voices = Sounds + MusicTracks;

    // 512 frames is about 10 ms at the mixer's rate: the order of block a device asks for at a time.
    private const int BlockFrames = 512;
    private const int BlockSamples = BlockFrames * Mixer.Channels;

    // Long enough that a PC with every core busy still decodes a block, short enough that a decoder that will
    // never give another frame fails the test rather than hanging it.
    private static readonly TimeSpan DecodingPatience = TimeSpan.FromSeconds(10);

    private const int WarmUpBlocks = 20;
    private const int MeasuredBlocks = 500;

    [Test]
    public void Render_IntoAWarmedBufferWithEveryVoicePlaying_AllocatesNothing()
    {
        // One sound longer than every block of the measurement together, played by all the sound voices at
        // once, so none of them plays out and leaves its voice while the bytes are being counted. What the
        // samples hold does not matter to the heap, and one buffer keeps the test's own memory small.
        var sound = new Sound(new float[(WarmUpBlocks + MeasuredBlocks + 1) * BlockSamples], Mixer.SampleRate);
        var mixer = new Mixer(Voices);
        for (var voice = 0; voice < Sounds; voice++)
        {
            mixer.Play(sound, OnNoBus, FullVolume, OwnPitch, loops: false);
        }

        // A real looping track beside them, decoded on its own thread as it plays: the budget is the frame
        // thread's, and what the decoding thread allocates is not counted here because it is not the frame.
        using var track = LoopingTrack();
        mixer.PlayMusic(track, OnNoBus, FullVolume);
        var mixed = new float[BlockSamples];

        var allocated = Allocation.Measure(WarmUpBlocks, MeasuredBlocks, _ => mixer.Render(mixed));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(mixer.Playing, Is.EqualTo(Voices), "every voice was still playing through the measured blocks");
            Assert.That(mixer.PlayingMusic, Is.EqualTo(MusicTracks));
        });
    }

    [Test]
    public void Render_WhileAMusicTracksDecoderIsBehind_AllocatesNothing()
    {
        // The hitch itself must cost the heap nothing: a game that drops behind for a second would otherwise
        // collect garbage in the middle of the gap the player is already hearing.
        var mixer = new Mixer(Voices);
        using var held = new HeldStream(Fixture.Open("chime.ogg"));
        using var track = LoopingTrack(held);
        mixer.PlayMusic(track, OnNoBus, FullVolume);
        var mixed = new float[BlockSamples];
        StarvedOnce(mixer, track, held, mixed);

        var allocated = Allocation.Measure(WarmUpBlocks, MeasuredBlocks, _ => mixer.Render(mixed));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(mixer.Starvations, Is.EqualTo(1), "the one stretch of silence was counted more than once");
        });
        held.Release();
    }

    [Test]
    public void StartingChangingAndEndingAVoice_OnAMixerFullOfThem_AllocatesNothing()
    {
        // A voice that outlasts the whole measurement, so each round starts, changes and ends one voice in a
        // mixer that already holds its limit: the walk over the voices in play is as long as it ever gets.
        var sound = new Sound(new float[BlockSamples], Mixer.SampleRate);
        var mixer = new Mixer(Voices);
        for (var voice = 0; voice < Voices - 1; voice++)
        {
            mixer.Play(sound, OnNoBus, FullVolume, OwnPitch, loops: true);
        }

        var allocated = Allocation.Measure(WarmUpBlocks, MeasuredBlocks, _ =>
        {
            var voice = mixer.Play(sound, OnNoBus, FullVolume, OwnPitch, loops: true);
            mixer.SetVolume(voice, 0.5f);
            mixer.SetPitch(voice, 2f);
            mixer.FadeOut(voice, 0.25f);
            mixer.Stop(voice);
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(mixer.Playing, Is.EqualTo(Voices - 1), "the looping voices never left");
        });
    }

    [Test]
    public void PumpingASoundDeviceWithEveryVoicePlaying_AllocatesNothingOnEitherThread()
    {
        // The frame thread's own mixing and the device thread's own copy, both over the goal's budget: a
        // collection in either is a gap the player hears (work/engine-audio/progress.md, T7). The sound runs
        // a whole handover longer than the measurement, because the frame mixes that far ahead of the device.
        var sound = new Sound(
            new float[(WarmUpBlocks + MeasuredBlocks + SoundDevice.BlocksAhead + 2) * BlockSamples],
            Mixer.SampleRate);
        var mixer = new Mixer(Voices);
        for (var voice = 0; voice < Sounds; voice++)
        {
            mixer.Play(sound, OnNoBus, FullVolume, OwnPitch, loops: false);
        }

        using var track = LoopingTrack();
        mixer.PlayMusic(track, OnNoBus, FullVolume);
        using var device = new TestSoundDevice();
        device.Play(mixer);
        var taken = new float[BlockSamples];

        var allocated = Allocation.Measure(WarmUpBlocks, MeasuredBlocks, _ =>
        {
            device.TheCallback(taken);
            device.Pump(AFrameAt144Fps);
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(device.Underruns, Is.Zero, "the frame thread fell behind the device");
            Assert.That(mixer.Playing, Is.EqualTo(Voices), "every voice was still playing through the measured blocks");
        });
    }

    [Test]
    public void CrossFadingBetweenTwoTracksAndBackAgain_AllocatesNothing()
    {
        // A cross-fade runs on the frame thread, from the same game code that asks for a sound, so the
        // tracks a caller comes back to must cost the heap nothing either (goal.md, *Performance*).
        using var packs = new AudioPacks();
        packs.Write(
            "base",
            AudioDefs.File(
                AudioDefs.Music("base:theme", "theme.ogg", loops: "true"),
                AudioDefs.Music("base:battle", "battle.ogg", loops: "true")),
            ("audio/base/theme.ogg", Fixture.Bytes("chime.ogg")),
            ("audio/base/battle.ogg", Fixture.Bytes("chime.ogg")));
        using var set = packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(Voices);
        using var music = new PackMusic(set.Lookup, mixer);
        var sounds = new PackSounds(set.Lookup, mixer);
        var load = ContentLoad.Of(
            set,
            ModuleDefTypes.Of(new SoundModule()),
            new RuleValueCatalogue([]),
            (defs, faults) =>
            {
                sounds.Load(defs, faults);
                music.Load(defs, faults);
            });
        music.Play(Theme);

        // Nothing is rendered between the two, so each round comes back to a track the round before left
        // fading out: the recovery runs every time rather than once.
        var allocated = Allocation.Measure(WarmUpBlocks, MeasuredBlocks, _ =>
        {
            music.CrossFadeTo(Battle, FadeSeconds);
            music.CrossFadeTo(Theme, FadeSeconds);
            music.Play(Theme);
        });

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, "the pack of tracks did not load");
            Assert.That(allocated, Is.Zero);
            Assert.That(mixer.PlayingMusic, Is.EqualTo(2), "the rounds started tracks rather than coming back to them");
        });
    }

    private const float FullVolume = 1f;
    private const float OwnPitch = 1f;

    // The frame a game on this engine is held to, which is the pace a host pumps its sound device at.
    private const float AFrameAt144Fps = 1f / 144f;

    // Long enough that a round's second cross-fade comes back to a track still fading out.
    private const float FadeSeconds = 1f;

    private static readonly NamespacedId Theme = new("base:theme");
    private static readonly NamespacedId Battle = new("base:battle");

    // No bus at all: what a bus's own volume and mute cost the heap is measured in BusAllocationTests.
    private static Bus OnNoBus => default;

    // The committed sound as a looping track, which never plays out however long a measurement runs.
    // Brings the mixer to the one stretch of silence this test measures, with no frame left anywhere that
    // could end it. The ring is filled to the brim before the file is held, so the decoding thread is asleep
    // rather than inside a read, and the ring is then emptied only as far as a whole block, so the silence
    // itself begins inside the measurement, after that thread has parked at the held read. A busy PC
    // schedules it late: a frame arriving after the silence began would end it, and the next stretch would be
    // counted a second time.
    private static void StarvedOnce(Mixer mixer, MusicTrack track, HeldStream held, float[] mixed)
    {
        Assert.That(
            SpinWait.SpinUntil(() => track.Ahead == MusicTrack.RingFrames, DecodingPatience),
            Is.True,
            "the decoder never filled the ring, so holding the file would have caught it inside a read");
        held.Hold();

        Assert.That(
            SpinWait.SpinUntil(() => Emptied(mixer, track, mixed) && held.Parked, DecodingPatience),
            Is.True,
            $"the decoding thread never parked at the held read: {track.Ahead} frames ahead of "
                + $"{MusicTrack.RingFrames}, parked {held.Parked}, ended {track.Ended}, "
                + $"fault '{track.Fault}', {mixer.Starvations} starvations");
        Assert.That(mixer.Starvations, Is.Zero, "the silence began before the decoder had parked");
    }

    // Renders a block while the track still holds one to give, and answers whether what is left of it is
    // under a block: a render over a ring the decoder may yet add to would start the stretch of silence too
    // early.
    private static bool Emptied(Mixer mixer, MusicTrack track, float[] mixed)
    {
        if (track.Ahead < BlockFrames)
        {
            return true;
        }

        mixer.Render(mixed);
        return false;
    }

    private static MusicTrack LoopingTrack(Stream? file = null)
    {
        var open = OggVorbisBlocks.Open(file ?? Fixture.Open("chime.ogg"));
        Assert.That(open.Refusal, Is.Null, "expected the track to open but it was refused");
        return MusicTrack.Of(new Economicon.Core.NamespacedId("base:theme"), open.Blocks!, loops: true);
    }
}
