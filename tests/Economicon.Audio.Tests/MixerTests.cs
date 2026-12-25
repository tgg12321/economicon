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

    private const float FullVolume = 1f;
    private const float OwnPitch = 1f;
    private const bool Once = false;
    private const bool Looping = true;

    // No bus at all, which is what a mixer with no content loaded plays a sound under: nothing above the
    // voice turns it down, so these tests read the voice's own volume off the mix. What a bus does to a
    // voice is BusTests.
    private static Bus OnNoBus => default;

    // Two stereo frames, each channel its own value, so a test can tell left from right and frame from frame.
    private static readonly float[] TwoFrames = [0.25f, -0.25f, 0.5f, -0.5f];

    // The same value in every channel of both frames, so a sum is the same shift on each of them.
    private static readonly float[] TwoEvenFrames = [0.125f, 0.125f, 0.125f, 0.125f];

    // Three quarters of full scale: two of them sum past it.
    private static readonly float[] ThreeQuartersOfFullScale = [0.75f, -0.75f];

    // Four frames climbing by a quarter, so reading them faster or slower lands on values a test can name
    // exactly: every step and half-step of this ramp is a number float holds without rounding.
    private static readonly float[] Ramp = [0f, 0f, 0.25f, 0.25f, 0.5f, 0.5f, 0.75f, 0.75f];

    [Test]
    public void Render_WithOneSoundPlaying_GivesThatSoundsSamples()
    {
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(SoundOf(TwoFrames), OnNoBus, FullVolume, OwnPitch, Once);

        var mixed = new float[TwoFrames.Length];
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(TwoFrames).AsCollection);
    }

    [Test]
    public void Render_PastTheEndOfASound_GivesSilence()
    {
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(SoundOf(TwoFrames), OnNoBus, FullVolume, OwnPitch, Once);

        var mixed = new float[TwoFrames.Length * 2];
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(new[] { 0.25f, -0.25f, 0.5f, -0.5f, 0f, 0f, 0f, 0f }).AsCollection);
    }

    [Test]
    public void Render_AcrossTwoCalls_CarriesOnWhereTheFirstLeftOff()
    {
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(SoundOf(TwoFrames), OnNoBus, FullVolume, OwnPitch, Once);

        var mixed = new float[2];
        mixer.Render(mixed);
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(new[] { 0.5f, -0.5f }).AsCollection);
    }

    [Test]
    public void Render_WithSeveralSoundsPlaying_SumsThem()
    {
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(SoundOf(TwoFrames), OnNoBus, FullVolume, OwnPitch, Once);
        mixer.Play(SoundOf(TwoEvenFrames), OnNoBus, FullVolume, OwnPitch, Once);

        var mixed = new float[TwoFrames.Length];
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(new[] { 0.375f, -0.125f, 0.625f, -0.375f }).AsCollection);
    }

    [Test]
    public void Render_WithASumPastFullScale_HoldsAtFullScale()
    {
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(SoundOf(ThreeQuartersOfFullScale), OnNoBus, FullVolume, OwnPitch, Once);
        mixer.Play(SoundOf(ThreeQuartersOfFullScale), OnNoBus, FullVolume, OwnPitch, Once);

        var mixed = new float[2];
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(new[] { 1f, -1f }).AsCollection);
    }

    [Test]
    public void Play_OfTheSameSoundTwice_GivesTwoVoicesThatBothSound()
    {
        var sound = SoundOf(TwoEvenFrames);
        var mixer = new Mixer(VoiceLimit);

        var first = mixer.Play(sound, OnNoBus, FullVolume, OwnPitch, Once);
        var second = mixer.Play(sound, OnNoBus, FullVolume, OwnPitch, Once);

        var mixed = new float[2];
        mixer.Render(mixed);

        Assert.Multiple(() =>
        {
            Assert.That(second, Is.Not.EqualTo(first));
            Assert.That(mixer.Playing, Is.EqualTo(2));
            Assert.That(mixed, Is.EqualTo(TwoEvenFramesSummed).AsCollection, "both voices were summed");
        });
    }

    [Test]
    public void Play_PastTheVoiceLimit_StopsTheVoiceThatHasBeenPlayingLongest()
    {
        // Long enough that no voice plays out and leaves on its own: whatever stops, the limit stopped it.
        var oldest = SoundOf(Long(0.5f));
        var middle = SoundOf(Long(0.25f));
        var newest = SoundOf(Long(0.125f));
        var mixer = new Mixer(2);
        var giving = mixer.Play(oldest, OnNoBus, FullVolume, OwnPitch, Once);
        mixer.Play(middle, OnNoBus, FullVolume, OwnPitch, Once);

        mixer.Play(newest, OnNoBus, FullVolume, OwnPitch, Once);

        var mixed = new float[2];
        mixer.Render(mixed);

        Assert.Multiple(() =>
        {
            Assert.That(mixer.IsPlaying(giving), Is.False);
            Assert.That(mixer.Playing, Is.EqualTo(2));
            Assert.That(mixed[0], Is.EqualTo(0.375f), "the middle and newest sounds, and none of the oldest");
        });
    }

    [Test]
    public void Play_AfterASoundHasPlayedOut_TakesTheVoiceItLeft()
    {
        var mixer = new Mixer(1);
        var played = mixer.Play(SoundOf(TwoFrames), OnNoBus, FullVolume, OwnPitch, Once);
        mixer.Render(new float[TwoFrames.Length]);

        var next = mixer.Play(SoundOf(TwoFrames), OnNoBus, FullVolume, OwnPitch, Once);

        Assert.Multiple(() =>
        {
            Assert.That(mixer.IsPlaying(next), Is.True);
            Assert.That(mixer.IsPlaying(played), Is.False, "a handle is never given out twice");
        });
    }

    [Test]
    public void Play_AtHalfVolume_HalvesTheSoundsSamples()
    {
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(SoundOf(TwoFrames), OnNoBus, volume: 0.5f, OwnPitch, Once);

        var mixed = new float[2];
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(new[] { 0.125f, -0.125f }).AsCollection);
    }

    [Test]
    public void SetVolume_OnAPlayingVoice_ChangesTheSamplesFromTheNextBlockOn()
    {
        var mixer = new Mixer(VoiceLimit);
        var voice = mixer.Play(SoundOf(Ramp), OnNoBus, FullVolume, OwnPitch, Looping);
        var before = new float[2];
        mixer.Render(before);

        var changed = mixer.SetVolume(voice, 0.5f);

        var after = new float[2];
        mixer.Render(after);

        Assert.Multiple(() =>
        {
            Assert.That(changed, Is.True);
            Assert.That(before[0], Is.Zero);
            Assert.That(after[0], Is.EqualTo(0.125f), "half of the ramp's second frame");
        });
    }

    [Test]
    public void SetPitch_OnAPlayingVoice_ReadsTheSoundFasterFromTheNextBlockOn()
    {
        var mixer = new Mixer(VoiceLimit);
        var voice = mixer.Play(SoundOf(Ramp), OnNoBus, FullVolume, OwnPitch, Looping);
        mixer.Render(new float[2]);

        var changed = mixer.SetPitch(voice, 2f);

        var mixed = new float[4];
        mixer.Render(mixed);

        Assert.Multiple(() =>
        {
            Assert.That(changed, Is.True);
            Assert.That(mixed, Is.EqualTo(EverySecondFrameOfTheRamp).AsCollection,
                "every second frame of the ramp, from where the voice had got to");
        });
    }

    [Test]
    public void Play_AtHalfPitch_ReadsEachFrameTwiceOverAndInterpolatesBetweenThem()
    {
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(SoundOf(Ramp), OnNoBus, FullVolume, pitch: 0.5f, Once);

        var mixed = new float[8];
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(TheRampReadAtHalfSpeed).AsCollection);
    }

    [Test]
    public void Render_OfASoundRecordedBelowTheMixersRate_ReadsItAsSlowlyAsItsOwnRateAsks()
    {
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(new Sound(Ramp, Mixer.SampleRate / 2), OnNoBus, FullVolume, OwnPitch, Once);

        var mixed = new float[8];
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(TheRampReadAtHalfSpeed).AsCollection);
    }

    [Test]
    public void Render_AcrossALoopingVoicesSeam_CarriesTheWaveformOnWithNoGapAndNoStep()
    {
        // A whole cycle of a sine, so the samples either side of the seam are a step of the same waveform:
        // the second pass begins exactly where the first would have carried on.
        float[] twoCycles = [.. SineCycle, .. SineCycle];
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(SoundOf(SineCycle), OnNoBus, FullVolume, OwnPitch, Looping);

        var mixed = new float[twoCycles.Length];
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(twoCycles).AsCollection);
    }

    [Test]
    public void Render_OfALoopingVoice_NeverEndsTheVoice()
    {
        var mixer = new Mixer(VoiceLimit);
        var voice = mixer.Play(SoundOf(TwoFrames), OnNoBus, FullVolume, OwnPitch, Looping);

        mixer.Render(new float[TwoFrames.Length * 5]);

        Assert.That(mixer.IsPlaying(voice), Is.True);
    }

    [Test]
    public void Stop_OnAPlayingVoice_TakesItOutOfTheVerySamplesRenderedNext()
    {
        var mixer = new Mixer(VoiceLimit);
        var voice = mixer.Play(SoundOf(Long(0.5f)), OnNoBus, FullVolume, OwnPitch, Looping);

        var stopped = mixer.Stop(voice);

        var mixed = new float[2];
        mixer.Render(mixed);

        Assert.Multiple(() =>
        {
            Assert.That(stopped, Is.True);
            Assert.That(mixer.IsPlaying(voice), Is.False);
            Assert.That(mixed, Is.EqualTo(Silence).AsCollection);
        });
    }

    [Test]
    public void FadeOut_OverAGivenTime_FallsOnTheQuarterCosineAndEndsOnSilence()
    {
        var mixer = new Mixer(VoiceLimit);
        var voice = mixer.Play(SoundOf(Long(FullVolume)), OnNoBus, FullVolume, OwnPitch, Looping);

        mixer.FadeOut(voice, FadeFrames / (float)Mixer.SampleRate);

        var mixed = new float[FadeFrames * Mixer.Channels];
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(QuarterCosineOverEightFrames).Within(1e-5).AsCollection);
    }

    [Test]
    public void FadeOut_OnceTheFadeIsDone_LeavesNoVoiceAndNoSound()
    {
        var mixer = new Mixer(VoiceLimit);
        var voice = mixer.Play(SoundOf(Long(FullVolume)), OnNoBus, FullVolume, OwnPitch, Looping);
        mixer.FadeOut(voice, FadeFrames / (float)Mixer.SampleRate);
        mixer.Render(new float[FadeFrames * Mixer.Channels]);

        var after = new float[2];
        mixer.Render(after);

        Assert.Multiple(() =>
        {
            Assert.That(mixer.IsPlaying(voice), Is.False);
            Assert.That(mixer.Playing, Is.Zero);
            Assert.That(after, Is.EqualTo(Silence).AsCollection);
        });
    }

    [Test]
    public void FadeOut_OverNoTimeAtAll_IsAStop()
    {
        var mixer = new Mixer(VoiceLimit);
        var voice = mixer.Play(SoundOf(Long(FullVolume)), OnNoBus, FullVolume, OwnPitch, Looping);

        mixer.FadeOut(voice, 0f);

        Assert.That(mixer.IsPlaying(voice), Is.False);
    }

    [Test]
    public void Stop_OnAVoiceThatHasAlreadyEnded_IsRefusedRatherThanLandingOnAnother()
    {
        var mixer = new Mixer(VoiceLimit);
        var played = mixer.Play(SoundOf(TwoFrames), OnNoBus, FullVolume, OwnPitch, Once);
        mixer.Render(new float[TwoFrames.Length]);
        var next = mixer.Play(SoundOf(Long(0.5f)), OnNoBus, FullVolume, OwnPitch, Looping);

        Assert.Multiple(() =>
        {
            Assert.That(mixer.Stop(played), Is.False);
            Assert.That(mixer.SetVolume(played, 0.5f), Is.False);
            Assert.That(mixer.SetPitch(played, 2f), Is.False);
            Assert.That(mixer.FadeOut(played, 0.1f), Is.False);
            Assert.That(mixer.IsPlaying(next), Is.True, "the voice that took its slot was left alone");
        });
    }

    [Test]
    public void Stop_OnAHandleOfNoVoiceAtAll_IsRefused()
    {
        var mixer = new Mixer(VoiceLimit);
        mixer.Play(SoundOf(Long(0.5f)), OnNoBus, FullVolume, OwnPitch, Looping);

        Assert.That(mixer.Stop(default), Is.False);
    }

    [TestCase(-0.1f)]
    [TestCase(1.1f)]
    public void Play_AtAVolumeOutsideTheRange_Throws(float volume)
    {
        var mixer = new Mixer(VoiceLimit);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => mixer.Play(SoundOf(TwoFrames), OnNoBus, volume, OwnPitch, Once));
    }

    [Test]
    public void Play_OfASoundWithNoSampleRate_ThrowsRatherThanLeavingAVoiceStuckOnOneFrame()
    {
        var mixer = new Mixer(VoiceLimit);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => mixer.Play(new Sound(TwoFrames, 0), OnNoBus, FullVolume, OwnPitch, Once));
    }

    [TestCase(0.1f)]
    [TestCase(5f)]
    public void Play_AtAPitchOutsideTheRange_Throws(float pitch)
    {
        var mixer = new Mixer(VoiceLimit);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => mixer.Play(SoundOf(TwoFrames), OnNoBus, FullVolume, pitch, Once));
    }

    // Eight frames the fade runs over, which is long enough to see its shape and short enough to write out.
    private const int FadeFrames = 8;

    // Half of the square root of two, which is where an equal-power fade sits halfway through: a fade linear
    // in amplitude would be at 0.5 there instead (work/engine-audio/progress.md, T2).
    private const float Half = 0.70710678f;

    // sin(pi/2 * n/8) for n from 7 down to 0, in both channels: full at the start, silent at the last frame.
    private static readonly float[] QuarterCosineOverEightFrames =
    [
        0.98078528f, 0.98078528f,
        0.92387953f, 0.92387953f,
        0.83146961f, 0.83146961f,
        Half, Half,
        0.55557023f, 0.55557023f,
        0.38268343f, 0.38268343f,
        0.19509032f, 0.19509032f,
        0f, 0f,
    ];

    // One whole cycle of a sine over eight frames, so looping it is a waveform that goes on rather than a
    // clip that restarts: the sample after the last is the one the first pass would have given next.
    private static readonly float[] SineCycle =
    [
        0f, 0f,
        Half, Half,
        1f, 1f,
        Half, Half,
        0f, 0f,
        -Half, -Half,
        -1f, -1f,
        -Half, -Half,
    ];

    // One frame of nothing at all: what a stopped or faded-out voice leaves behind.
    private static readonly float[] Silence = [0f, 0f];

    // Two voices of the even two-frame sound, summed.
    private static readonly float[] TwoEvenFramesSummed = [0.25f, 0.25f];

    // The ramp read at twice its own speed, from its second frame on.
    private static readonly float[] EverySecondFrameOfTheRamp = [0.25f, 0.25f, 0.75f, 0.75f];

    // The ramp read at half speed: each of its frames and the point halfway to the next.
    private static readonly float[] TheRampReadAtHalfSpeed =
        [0f, 0f, 0.125f, 0.125f, 0.25f, 0.25f, 0.375f, 0.375f];

    private static Sound SoundOf(float[] samples) => new(samples, Mixer.SampleRate);

    // A sound of one value, longer than any block a test renders, so it is still playing at the end and
    // whatever stopped it was the call under test rather than its own last frame.
    private static float[] Long(float value)
    {
        var samples = new float[4096];
        Array.Fill(samples, value);
        return samples;
    }
}
