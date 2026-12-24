// SPDX-License-Identifier: AGPL-3.0-only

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

    private const int WarmUpBlocks = 20;
    private const int MeasuredBlocks = 500;

    [Test]
    public void Render_IntoAWarmedBufferWithEveryVoicePlaying_AllocatesNothing()
    {
        // One sound longer than every block of the measurement together, played by all the voices at once,
        // so none of them plays out and leaves its voice while the bytes are being counted. What the samples
        // hold does not matter to the heap, and one buffer keeps the test's own memory small.
        var sound = new Sound(new float[(WarmUpBlocks + MeasuredBlocks + 1) * BlockSamples], Mixer.SampleRate);
        var mixer = new Mixer(Voices);
        for (var voice = 0; voice < Voices; voice++)
        {
            mixer.Play(sound, OnNoBus, FullVolume, OwnPitch, loops: false);
        }

        var mixed = new float[BlockSamples];

        var allocated = Allocation.Measure(WarmUpBlocks, MeasuredBlocks, _ => mixer.Render(mixed));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(mixer.Playing, Is.EqualTo(Voices), "every voice was still playing through the measured blocks");
        });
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

    private const float FullVolume = 1f;
    private const float OwnPitch = 1f;

    // No bus at all: what a bus's own volume and mute cost the heap is measured in BusAllocationTests.
    private static Bus OnNoBus => default;
}
