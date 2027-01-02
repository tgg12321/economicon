// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Mercator.Core;
using NUnit.Framework;

namespace Mercator.Audio.Tests;

/// <summary>
/// What the mixer makes of a music track: the samples a track being decoded ahead of it reaches the mix as,
/// the seam a loop goes over, a cross-fade from one track into another, and what it plays and counts when a
/// decoder falls behind (goal.md, *Music streams*; work/engine-audio/progress.md, T6).
/// </summary>
// The bytes held are measured from this process's own heap, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class MixerMusicTests
{
    private const int VoiceLimit = 4;
    private const float FullVolume = 1f;

    // 512 frames is about 10 ms at the mixer's rate: the order of block a device asks for at a time.
    private const int BlockFrames = 512;

    // The committed track: 60 seconds, which is 60 seconds of the mixer's own rate once read over it.
    private const int LongTrackFrames = 60 * Mixer.SampleRate;
    private const int LongTrackSampleBytes = LongTrackFrames * Mixer.Channels * sizeof(float);
    private const int FramesOfSlack = 4;

    // How much more a long track played through may hold than a short one: one ring, where the long track's
    // samples are 23 MB. What any track holds besides its samples differs by machine, so a track is held to
    // another on the same machine and not to a number of bytes (MusicTrackTests).
    private const int MostBytesALongTrackAdds = MusicTrack.RingFrames * Mixer.Channels * sizeof(float);

    // The heap measured is the whole test program's, and what it lets go of or takes for itself meanwhile falls on
    // whichever track is being measured: the short one alone has read 361,496 bytes and 1,004,544. So the least the
    // long track held in any round is judged against the most the short one did. Samples that are kept are 23 MB in
    // every round of the long track.
    private const int MostRounds = 5;

    // What four more minutes of a looping track may add to that. Nothing is meant to: the ring and the
    // decoder's buffers are made when the file opens and the loop makes a new reader over the same file, so
    // anything here beyond the slack a measured heap carries would be a reader or a buffer left behind.
    private const int GrowthOverFourMinutes = MusicTrack.RingFrames * Mixer.Channels * sizeof(float);

    // Half a second, which fits inside the ring, so a whole cross-fade can be rendered without the decoder
    // having to keep up with a test that renders as fast as it can.
    private const float FadeSeconds = 0.5f;
    private const int FadeFrames = (int)(FadeSeconds * Mixer.SampleRate);

    // The fade's shape at its half-way point: both voices at the quarter cosine of a quarter turn, which is
    // where a fade out and the fade in paired with it hold their power steady between them.
    private const float HalfWayGain = 0.70710678f;
    private const float Tolerance = 0.002f;

    // No bus at all, which is what a mixer with no content loaded plays under: nothing above the voice turns
    // it down, so these tests read the voice's own volume off the mix.
    private static Bus OnNoBus => default;

    private static readonly NamespacedId Theme = new("base:theme");
    private static readonly NamespacedId Other = new("base:other");
    private static readonly TimeSpan DecodingPatience = TimeSpan.FromSeconds(60);

    [Test]
    public void PlayMusic_WhileItsDecoderIsHeld_PlaysWhatIsDecodedWithoutWaitingOnIt()
    {
        var mixer = new Mixer(VoiceLimit);
        using var held = new HeldStream(Fixture.Open("chime.ogg"));
        using var track = TrackOf(held, loops: true);
        Decoded(track, BlockFrames);
        held.Hold();

        var mixed = new float[BlockFrames * Mixer.Channels];
        var started = Stopwatch.StartNew();
        mixer.PlayMusic(track, OnNoBus, FullVolume);
        mixer.Render(mixed);
        started.Stop();

        Assert.Multiple(() =>
        {
            // The decoder is held for as long as the test needs, so anything short of that is proof the
            // mixer did not wait on it. The bound is loose because the owner games on this PC while agents
            // work: a frame thread can be held off a core for a while here without the engine being at fault.
            Assert.That(
                started.Elapsed,
                Is.LessThan(TimeSpan.FromSeconds(2)),
                "starting and mixing a track waited on the decoder");
            Assert.That(mixed.Any(sample => sample != 0f), Is.True, "the mix was silence");
            Assert.That(mixer.Starvations, Is.Zero, "the ring was not full enough to mix one block from");
        });
        held.Release();
    }

    [Test]
    public void Render_ToTheEndOfATrackOfAWholeMinute_PlaysEveryFrameAndHoldsOnlyItsBuffers()
    {
        var (aLongTrackHeld, aShortTrackHeld) = (long.MaxValue, long.MinValue);
        for (var round = 0;
            round < MostRounds && (round == 0 || aLongTrackHeld - aShortTrackHeld >= MostBytesALongTrackAdds);
            round++)
        {
            aShortTrackHeld = Math.Max(aShortTrackHeld, HeldAfterAMinuteOfAShortTrack());
            aLongTrackHeld = Math.Min(aLongTrackHeld, HeldAfterALongTrackPlayedToItsEnd());
        }

        Assert.That(
            aLongTrackHeld - aShortTrackHeld,
            Is.LessThan(MostBytesALongTrackAdds),
            $"playing the track to its end held {aLongTrackHeld} bytes and a minute of a short one "
            + $"{aShortTrackHeld}, where the long one's samples are {LongTrackSampleBytes}");
    }

    private static long HeldAfterALongTrackPlayedToItsEnd()
    {
        var atRest = GC.GetTotalMemory(forceFullCollection: true);
        var mixer = new Mixer(VoiceLimit);
        using var track = TrackOf(Fixture.Open("tone-long.ogg"), loops: false);
        var voice = mixer.PlayMusic(track, OnNoBus, FullVolume);

        var frames = RenderedToTheEnd(mixer, track, voice);
        var held = GC.GetTotalMemory(forceFullCollection: true) - atRest;

        Assert.Multiple(() =>
        {
            Assert.That(frames, Is.EqualTo(LongTrackFrames).Within(FramesOfSlack));
            Assert.That(mixer.IsPlaying(voice), Is.False, "the voice outlasted the track");
            Assert.That(mixer.Starvations, Is.Zero, "the decoder fell behind a test that waited for it");
        });
        return held;
    }

    // What a looping track of a second or so holds once it has played for as long as the long one does.
    private static long HeldAfterAMinuteOfAShortTrack()
    {
        var atRest = GC.GetTotalMemory(forceFullCollection: true);
        var mixer = new Mixer(VoiceLimit);
        using var track = TrackOf(Fixture.Open("chime.ogg"), loops: true);
        mixer.PlayMusic(track, OnNoBus, FullVolume);
        Rendered(mixer, track, new float[BlockFrames * Mixer.Channels], minutes: 1);
        return GC.GetTotalMemory(forceFullCollection: true) - atRest;
    }

    [Test]
    [Category("Slow")]
    public void Render_OverSeveralMinutesOfALoopingTrack_HoldsOnlyItsBuffersHoweverLongItPlays()
    {
        // Five minutes of a track that is a minute long, so the file is decoded from its first byte again
        // five times over: a reader that was left behind at each loop would show here as memory that grew
        // between the first minute and the fifth. The buffers themselves are what the first minute measures,
        // and the decoder sizes those for the file it opened, so the growth is what this asserts.
        var mixer = new Mixer(VoiceLimit);
        using var track = TrackOf(Fixture.Open("tone-long.ogg"), loops: true);
        mixer.PlayMusic(track, OnNoBus, FullVolume);
        var mixed = new float[BlockFrames * Mixer.Channels];

        Rendered(mixer, track, mixed, minutes: 1);
        var afterOne = HeldWithTheRingFull(track);
        Rendered(mixer, track, mixed, minutes: 4);
        var grew = HeldWithTheRingFull(track) - afterOne;

        Assert.Multiple(() =>
        {
            Assert.That(mixer.PlayingMusic, Is.EqualTo(1), "the looping track stopped playing");
            Assert.That(
                grew,
                Is.LessThan(GrowthOverFourMinutes),
                $"four more minutes of the track held {grew} bytes more");
        });
    }

    // A minute ends where the track loops, and the decoder holds two readers of some 450 KB while it opens the file again.
    private static long HeldWithTheRingFull(MusicTrack track)
    {
        Decoded(track, MusicTrack.RingFrames);
        return GC.GetTotalMemory(forceFullCollection: true);
    }

    // A file recorded at the mixer's own rate needs no interpolating, so what a looping track mixes is the
    // file's own samples over and over: a gap, a repeated block or a click at the seam is a difference from
    // that, and this asserts every sample of two whole passes.
    [TestCase("chime.ogg", TestName = "Render_AcrossTheLoopPointOfACompressedTrack_CarriesTheWaveformOn")]
    [TestCase("chime.wav", TestName = "Render_AcrossTheLoopPointOfAnUncompressedTrack_CarriesTheWaveformOn")]
    public void Render_AcrossTheLoopPointOfATrack_CarriesTheWaveformOn(string file)
    {
        var samples = TheFileOf(file);
        var frames = (samples.Length / Mixer.Channels * 2) + 64;
        var mixer = new Mixer(VoiceLimit);
        using var track = TrackOf(Fixture.Open(file), loops: true);
        mixer.PlayMusic(track, OnNoBus, FullVolume);
        Decoded(track, frames);

        var mixed = new float[frames * Mixer.Channels];
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(Twice(samples, mixed.Length)).AsCollection);
    }

    [Test]
    public void FadeIn_OverATrackFadedOutWithIt_HoldsThePowerSteadyAndLeavesOnlyTheNewTrackPlaying()
    {
        // One track in the left channel and one in the right, so one mix says what each voice is playing at:
        // the left samples are the old track's gain and the right ones the new track's.
        var mixer = new Mixer(VoiceLimit);
        using var going = TrackOf(new MemoryStream(OnOneSide(left: true)), loops: true, Theme);
        using var coming = TrackOf(new MemoryStream(OnOneSide(left: false)), loops: true, Other);
        var old = mixer.PlayMusic(going, OnNoBus, FullVolume);
        Decoded(going, FadeFrames + 2);

        var fresh = mixer.PlayMusic(coming, OnNoBus, FullVolume);
        Decoded(coming, FadeFrames + 2);
        mixer.FadeOut(old, FadeSeconds);
        mixer.FadeIn(fresh, FadeSeconds);
        var mixed = new float[(FadeFrames + 2) * Mixer.Channels];
        mixer.Render(mixed);

        Assert.Multiple(() =>
        {
            Assert.That(mixed[0], Is.EqualTo(1f).Within(Tolerance), "the old track did not start at its own volume");
            Assert.That(mixed[1], Is.EqualTo(0f).Within(Tolerance), "the new track did not start from silence");
            Assert.That(
                mixed[FadeFrames],
                Is.EqualTo(HalfWayGain).Within(Tolerance),
                "the old track was not at the quarter cosine half way through the fade");
            Assert.That(
                mixed[FadeFrames + 1],
                Is.EqualTo(HalfWayGain).Within(Tolerance),
                "the new track was not at the quarter cosine half way through the fade");
            Assert.That(mixed[^2], Is.EqualTo(0f).Within(Tolerance), "the old track was still sounding at the end");
            Assert.That(mixed[^1], Is.EqualTo(1f).Within(Tolerance), "the new track was not at its own volume");
            Assert.That(mixer.IsPlaying(old), Is.False, "the faded-out track still held a voice");
            Assert.That(mixer.IsPlaying(fresh), Is.True);
            Assert.That(mixer.PlayingMusic, Is.EqualTo(1));
        });
    }

    [Test]
    public void BringMusicBackUp_OnATrackPartWayThroughAFadeOut_CarriesItsGainOnAndEndsAtItsOwnVolume()
    {
        // One track sounding at full scale in the left channel, so one mix reads as the gain the voice is
        // playing at: what the fade leaves it on falls out of the samples themselves.
        var mixer = new Mixer(VoiceLimit);
        using var track = TrackOf(new MemoryStream(OnOneSide(left: true)), loops: true, Theme);
        var voice = mixer.PlayMusic(track, OnNoBus, FullVolume);
        Decoded(track, FadeFrames);
        mixer.FadeOut(voice, FadeSeconds);
        var falling = new float[FadeFrames / 2 * Mixer.Channels];
        mixer.Render(falling);

        mixer.BringMusicBackUp(voice);
        Decoded(track, FadeFrames / 2);
        var rising = new float[FadeFrames / 2 * Mixer.Channels];
        mixer.Render(rising);

        Assert.Multiple(() =>
        {
            Assert.That(falling[^2], Is.EqualTo(HalfWayGain).Within(Tolerance), "the fade out never reached half way");
            Assert.That(
                rising[0],
                Is.EqualTo(HalfWayGain).Within(Tolerance),
                "the track came back from silence or from full scale rather than the gain it had reached");
            Assert.That(
                rising[^2],
                Is.EqualTo(FullVolume).Within(Tolerance),
                "the track did not come back to its own volume");
            Assert.That(mixer.IsPlaying(voice), Is.True, "the track was left to die after being asked for again");
        });
    }

    [Test]
    public void FadeOut_OverATrackPartWayThroughAFadeIn_FallsFromTheGainItHadReached()
    {
        var mixer = new Mixer(VoiceLimit);
        using var track = TrackOf(new MemoryStream(OnOneSide(left: true)), loops: true, Theme);
        var voice = mixer.PlayMusic(track, OnNoBus, FullVolume);
        Decoded(track, FadeFrames);
        mixer.FadeIn(voice, FadeSeconds);
        var rising = new float[FadeFrames / 2 * Mixer.Channels];
        mixer.Render(rising);

        mixer.FadeOut(voice, FadeSeconds);
        Decoded(track, FadeFrames / 2);
        var falling = new float[FadeFrames / 2 * Mixer.Channels];
        mixer.Render(falling);

        Assert.Multiple(() =>
        {
            Assert.That(rising[^2], Is.EqualTo(HalfWayGain).Within(Tolerance), "the fade in never reached half way");
            Assert.That(
                falling[0],
                Is.EqualTo(HalfWayGain).Within(Tolerance),
                "the fade out jumped to full scale rather than falling from the gain the track had reached");
            Assert.That(falling[^2], Is.EqualTo(0f).Within(Tolerance), "the track was still sounding at the fade's end");
        });
    }

    [Test]
    public void Render_WhileATracksDecoderIsBehind_PlaysSilenceAndCountsTheStretchOnce()
    {
        var mixer = new Mixer(VoiceLimit);
        using var held = new HeldStream(Fixture.Open("chime.ogg"));
        using var track = TrackOf(held, loops: true);
        mixer.PlayMusic(track, OnNoBus, FullVolume);

        // The ring plays as the track until it runs dry; the blocks after that have nothing to play at all.
        var starved = new float[BlockFrames * Mixer.Channels];
        DryTrack.AboutToStarve(mixer, track, held, starved);
        while (mixer.Starvations == 0)
        {
            mixer.Render(starved);
        }

        var framesWhenItRanDry = mixer.StarvedFrames;
        for (var block = 0; block < 4; block++)
        {
            mixer.Render(starved);
        }

        Assert.Multiple(() =>
        {
            Assert.That(starved, Is.All.Zero, "a starved track played something rather than silence");
            Assert.That(
                mixer.StarvedFrames - framesWhenItRanDry,
                Is.EqualTo(4 * BlockFrames),
                "the frames of silence were not all counted");
            Assert.That(mixer.Starvations, Is.EqualTo(1), "a stretch of silence was counted more than once");
            Assert.That(mixer.Refusals, Is.EqualTo(1), "the stretch was reported more than once");
            Assert.That(mixer.RefusalAt(0).Cause, Is.EqualTo(SoundRefused.DecoderStarved));
            Assert.That(mixer.RefusalAt(0).Sound, Is.EqualTo(Theme));
            Assert.That(mixer.PlayingAt(0).Starving, Is.True, "an agent reading the mixer could not see it");
        });
        held.Release();
    }

    [Test]
    public void Render_AfterADecoderCaughtUpAndFellBehindAgain_CountsBothStretches()
    {
        var mixer = new Mixer(VoiceLimit);
        using var held = new HeldStream(Fixture.Open("chime.ogg"));
        using var track = TrackOf(held, loops: true);
        mixer.PlayMusic(track, OnNoBus, FullVolume);
        var mixed = new float[BlockFrames * Mixer.Channels];

        Starve(mixer, track, held, mixed);
        Starve(mixer, track, held, mixed);

        Assert.That(mixer.Starvations, Is.EqualTo(2));
    }

    [Test]
    public void Render_AfterTheFileOfAPlayingTrackGoesAway_PlaysWhatWasDecodedThenEndsTheVoiceSayingWhy()
    {
        var mixer = new Mixer(VoiceLimit);
        using var held = new HeldStream(Fixture.Open("tone-long.ogg"));
        using var track = TrackOf(held, loops: false);
        var voice = mixer.PlayMusic(track, OnNoBus, FullVolume);
        Decoded(track, BlockFrames);

        held.Break();
        var playedOn = RenderedToTheEnd(mixer, track, voice);

        Assert.Multiple(() =>
        {
            Assert.That(playedOn, Is.GreaterThan(0), "nothing of what was decoded was played");
            Assert.That(
                playedOn,
                Is.LessThan(LongTrackFrames),
                "the whole track played, so the file never went away under it");
            Assert.That(track.Fault, Is.Not.Null, "the track did not say why it stopped");
            Assert.That(mixer.Refusals, Is.EqualTo(1), "an agent reading the mixer could not see why");
            Assert.That(mixer.RefusalAt(0).Cause, Is.EqualTo(SoundRefused.Unplayable));
            Assert.That(mixer.RefusalAt(0).Sound, Is.EqualTo(Theme));
        });
    }

    [Test]
    public void PlayMusic_PastTheMusicVoicesAMixerHas_GivesTheOldestTrackAwayAndSaysSo()
    {
        var mixer = new Mixer(VoiceLimit);
        var tracks = new MusicTrack[Mixer.MusicVoices + 1];
        var voices = new Voice[tracks.Length];
        for (var at = 0; at < tracks.Length; at++)
        {
            tracks[at] = TrackOf(Fixture.Open("chime.ogg"), loops: true);
            voices[at] = mixer.PlayMusic(tracks[at], OnNoBus, FullVolume);
        }

        try
        {
            Assert.Multiple(() =>
            {
                Assert.That(mixer.PlayingMusic, Is.EqualTo(Mixer.MusicVoices));
                Assert.That(mixer.IsPlaying(voices[0]), Is.False, "the oldest track kept its voice");
                Assert.That(mixer.IsPlaying(voices[^1]), Is.True, "the track just asked for is not playing");
                Assert.That(mixer.RefusalAt(0).Cause, Is.EqualTo(SoundRefused.VoiceLimit));
            });
        }
        finally
        {
            foreach (var track in tracks)
            {
                track.Dispose();
            }
        }
    }

    [Test]
    public void PlayingAt_OverAMixerPlayingASoundAndATrack_ReportsTheTrackAsOneThatStreams()
    {
        var mixer = new Mixer(VoiceLimit);
        using var track = TrackOf(Fixture.Open("chime.ogg"), loops: true);
        mixer.Play(new Sound(new float[Mixer.Channels], Mixer.SampleRate), OnNoBus, FullVolume, 1f, loops: false);
        mixer.PlayMusic(track, OnNoBus, FullVolume);
        Decoded(track, BlockFrames);

        Assert.Multiple(() =>
        {
            Assert.That(mixer.Playing, Is.EqualTo(2));
            Assert.That(mixer.PlayingAt(0).Streams, Is.False);
            Assert.That(mixer.PlayingAt(1).Streams, Is.True);
            Assert.That(mixer.PlayingAt(1).Sound, Is.EqualTo(Theme));
            Assert.That(mixer.PlayingAt(1).Loops, Is.True);
            Assert.That(mixer.PlayingAt(1).Ahead, Is.GreaterThan(0));
        });
    }

    // Holds the decoder until the track runs dry, then lets it catch up again: one stretch of silence.
    private static void Starve(Mixer mixer, MusicTrack track, HeldStream held, float[] mixed)
    {
        DryTrack.AboutToStarve(mixer, track, held, mixed);
        var starvations = mixer.Starvations;
        while (mixer.Starvations == starvations)
        {
            mixer.Render(mixed);
        }

        held.Release();
    }

    // Renders <paramref name="minutes"/> of a track that is playing, waiting for the decoder as a device
    // playing in real time would.
    private static void Rendered(Mixer mixer, MusicTrack track, float[] mixed, int minutes)
    {
        for (var block = 0; block < minutes * 60 * Mixer.SampleRate / BlockFrames; block++)
        {
            Decoded(track, BlockFrames);
            mixer.Render(mixed);
        }
    }

    // Renders the whole of a track in blocks, waiting for the decoder as a device playing in real time
    // would, and gives back how many frames it played.
    private static int RenderedToTheEnd(Mixer mixer, MusicTrack track, Voice voice)
    {
        var mixed = new float[BlockFrames * Mixer.Channels];
        var frames = 0;
        while (mixer.IsPlaying(voice))
        {
            Decoded(track, BlockFrames);
            mixer.Render(mixed);

            // The last block of a track is a part block: what the voice played of it is what was left.
            frames += mixer.IsPlaying(voice) ? BlockFrames : LastFramesOf(mixed);
        }

        return frames;
    }

    // How many frames of the last block the track reached, found from the end of the mix: the track's own
    // samples are never exactly zero for a whole frame, so the silence after them is what it did not fill.
    private static int LastFramesOf(float[] mixed)
    {
        var frames = mixed.Length / Mixer.Channels;
        while (frames > 0 && mixed[((frames - 1) * Mixer.Channels) + 1] == 0f)
        {
            frames--;
        }

        return frames;
    }

    // Waits until the track has decoded <paramref name="frames"/> frames ahead, which is what a test does
    // where a device would simply play what is there and let the mixer count what is not.
    private static void Decoded(MusicTrack track, int frames)
    {
        Assert.That(
            SpinWait.SpinUntil(() => track.Ahead >= frames || track.Decoded, DecodingPatience),
            Is.True,
            $"the decoder gave fewer than {frames} frames in time");
    }

    private static MusicTrack TrackOf(Stream file, bool loops, NamespacedId? id = null)
    {
        var open = Begins(file, "OggS"u8) ? OggVorbisBlocks.Open(file) : WavBlocks.Open(file);
        Assert.That(open.Refusal, Is.Null, "expected the file to open but it was refused");
        return MusicTrack.Of(id ?? Theme, open.Blocks!, loops);
    }

    private static bool Begins(Stream file, ReadOnlySpan<byte> mark)
    {
        Span<byte> first = stackalloc byte[4];
        file.ReadExactly(first);
        file.Position = 0;
        return first.SequenceEqual(mark);
    }

    private static float[] TheFileOf(string file)
    {
        var read = file.EndsWith(".ogg", StringComparison.Ordinal)
            ? OggVorbis.Read(Fixture.Open(file))
            : Wav.Read(Fixture.Open(file));
        Assert.That(read.Refusal, Is.Null, "expected the file to be read whole but it was refused");
        return read.Sound.Samples.ToArray();
    }

    private static float[] Twice(float[] samples, int length)
    {
        var twice = new float[length];
        for (var sample = 0; sample < length; sample++)
        {
            twice[sample] = samples[sample % samples.Length];
        }

        return twice;
    }

    // A track of full scale in one channel and silence in the other, at the mixer's own rate so that what
    // comes out of it is what went in, and short enough to be a loop the ring always has ready.
    private static byte[] OnOneSide(bool left)
    {
        var values = new short[256 * 2];
        for (var frame = 0; frame < 256; frame++)
        {
            values[(frame * 2) + (left ? 0 : 1)] = short.MaxValue;
        }

        return WaveFile.Stereo(values);
    }
}
