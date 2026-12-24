// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>
/// What the mixer gives a caller that asks for samples: the sound's own samples, several sounds summed, and
/// a sum held at full scale. Nothing here opens an audio device (work/engine-audio/progress.md, T1).
/// </summary>
internal sealed class MixerTests
{
    private const int VoiceLimit = 4;

    // Two stereo frames, each channel its own value, so a test can tell left from right and frame from frame.
    private static readonly float[] TwoFrames = [0.25f, -0.25f, 0.5f, -0.5f];

    // The same value in every channel of both frames, so a sum is the same shift on each of them.
    private static readonly float[] TwoEvenFrames = [0.125f, 0.125f, 0.125f, 0.125f];

    // Three quarters of full scale: two of them sum past it.
    private static readonly float[] ThreeQuartersOfFullScale = [0.75f, -0.75f];

    [Test]
    public void Render_WithOneSoundPlaying_GivesThatSoundsSamples()
    {
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(TwoFrames);

        var mixed = new float[TwoFrames.Length];
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(TwoFrames).AsCollection);
    }

    [Test]
    public void Render_PastTheEndOfASound_GivesSilence()
    {
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(TwoFrames);

        var mixed = new float[TwoFrames.Length * 2];
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(new[] { 0.25f, -0.25f, 0.5f, -0.5f, 0f, 0f, 0f, 0f }).AsCollection);
    }

    [Test]
    public void Render_AcrossTwoCalls_CarriesOnWhereTheFirstLeftOff()
    {
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(TwoFrames);

        var mixed = new float[2];
        mixer.Render(mixed);
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(new[] { 0.5f, -0.5f }).AsCollection);
    }

    [Test]
    public void Render_WithSeveralSoundsPlaying_SumsThem()
    {
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(TwoFrames);
        mixer.Play(TwoEvenFrames);

        var mixed = new float[TwoFrames.Length];
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(new[] { 0.375f, -0.125f, 0.625f, -0.375f }).AsCollection);
    }

    [Test]
    public void Render_WithASumPastFullScale_HoldsAtFullScale()
    {
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(ThreeQuartersOfFullScale);
        mixer.Play(ThreeQuartersOfFullScale);

        var mixed = new float[2];
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(new[] { 1f, -1f }).AsCollection);
    }

    [Test]
    public void Play_WithEveryVoiceTaken_IsRefused()
    {
        var mixer = new Mixer(VoiceLimit);
        for (var voice = 0; voice < VoiceLimit; voice++)
        {
            mixer.Play(TwoFrames);
        }

        Assert.That(mixer.Play(TwoFrames), Is.False);
    }

    [Test]
    public void Play_AfterASoundHasPlayedOut_TakesTheVoiceItLeft()
    {
        var mixer = new Mixer(1);
        mixer.Play(TwoFrames);
        mixer.Render(new float[TwoFrames.Length]);

        Assert.That(mixer.Play(TwoFrames), Is.True);
    }
}
