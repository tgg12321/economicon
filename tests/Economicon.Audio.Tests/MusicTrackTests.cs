// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>
/// A track decoded ahead of the frame thread into its ring: every frame of the file at the mixer's own rate,
/// the seam a loop goes over, and the memory it holds while a track of minutes plays
/// (goal.md, *Music streams*; work/engine-audio/progress.md, T6).
/// </summary>
// The bytes held are measured from this process's own heap, so nothing else may run beside it.
[NonParallelizable]
internal sealed class MusicTrackTests
{
    // The committed track: 60 seconds of 22,050 Hz mono, which is 60 seconds of the mixer's 48,000 once the
    // track has read it over its own rate.
    private const int TrackSeconds = 60;
    private const int TrackFrames = TrackSeconds * Mixer.SampleRate;
    private const int TrackSampleBytes = TrackFrames * Mixer.Channels * sizeof(float);

    // What the track may hold at once: its ring (256 KB), the block it decodes into, the decoder's own
    // buffers and what the file stream buffers. Measured over this track it holds 811 KB half way through
    // and 797 KB at the end, so four times the ring leaves room for a decoder that buffers differently on
    // another machine while still being a twenty-second of what the track would cost held whole: a track
    // that held its file rather than a ring of it could not pass, and one that grew as it played could not
    // either.
    private const int MostBytesHeld = 4 * MusicTrack.RingFrames * Mixer.Channels * sizeof(float);

    // The last output frame of a 22,050 Hz file falls between two of the file's own frames, so the track
    // gives a frame or two fewer than the whole seconds it holds.
    private const int FramesOfSlack = 4;

    private static readonly NamespacedId Id = new("base:theme");

    // Long enough that a PC with every core busy still decodes a block, short enough that a track that will
    // never give another frame fails the test rather than hanging it.
    private static readonly TimeSpan DecodingPatience = TimeSpan.FromSeconds(10);

    [Test]
    public void Ready_OverATrackFarLongerThanItsRing_GivesEveryFrameOfItAtTheMixersRate()
    {
        using var track = Opened("tone-long.ogg", loops: false);

        var frames = Drained(track);

        Assert.That(frames, Is.EqualTo(TrackFrames).Within(FramesOfSlack));
    }

    [Test]
    public void Ready_OverATrackFarLongerThanItsRing_HoldsItsRingRatherThanTheTrack()
    {
        var atRest = GC.GetTotalMemory(forceFullCollection: true);
        using var track = Opened("tone-long.ogg", loops: false);

        Drained(track, upTo: TrackFrames / 2);
        var halfWay = GC.GetTotalMemory(forceFullCollection: true) - atRest;
        Drained(track);
        var atTheEnd = GC.GetTotalMemory(forceFullCollection: true) - atRest;

        Assert.Multiple(() =>
        {
            Assert.That(
                halfWay,
                Is.LessThan(MostBytesHeld),
                $"half way through the track it held {halfWay} bytes, where its samples are {TrackSampleBytes}");
            Assert.That(
                atTheEnd,
                Is.LessThan(MostBytesHeld),
                $"at the end of the track it held {atTheEnd} bytes, where its samples are {TrackSampleBytes}");
        });
    }

    [Test]
    public void Ended_AfterTheLastFrameOfATrackThatDoesNotLoop_IsTrue()
    {
        using var track = Opened("chime.ogg", loops: false);

        Drained(track);

        Assert.That(track.Ended, Is.True);
    }

    [Test]
    public void Ended_OverALoopingTrackPlayedPastItsLastFrame_IsNeverTrue()
    {
        using var track = Opened("chime.ogg", loops: true);

        Drained(track, upTo: TheFileOf("chime.ogg").Length / Mixer.Channels * 2);

        Assert.That(track.Ended, Is.False);
    }

    // A file recorded at the mixer's own rate needs no interpolating, so what comes out of a looping track is
    // the file's own samples over and over: a gap, a repeated block or a click at the seam is a difference
    // from that, and this asserts every sample of two whole passes.
    [TestCase("chime.ogg", TestName = "Ready_OverALoopingCompressedTrack_CarriesOnFromItsLastFrameToItsFirst")]
    [TestCase("chime.wav", TestName = "Ready_OverALoopingUncompressedTrack_CarriesOnFromItsLastFrameToItsFirst")]
    public void Ready_OverALoopingTrack_CarriesOnFromItsLastFrameToItsFirst(string file)
    {
        var samples = TheFileOf(file);
        var frames = samples.Length / Mixer.Channels;
        using var track = Opened(file, loops: true);

        var played = Played(track, (frames * 2) + 64);

        Assert.That(played, Is.EqualTo(Twice(samples, played.Length)).AsCollection);
    }

    [Test]
    public void Ready_OverATrackRecordedBelowTheMixersRate_StartsAtTheFilesOwnFirstFrame()
    {
        using var track = Opened("tone-long.ogg", loops: false);

        var played = Played(track, 1);

        // The 22,050 Hz track's first output frame falls exactly on the file's first frame, whatever the rate
        // conversion does to the frames after it.
        Assert.That(played[0], Is.EqualTo(TheFileOf("tone-long.ogg", whole: false)[0]).Within(0.0001f));
    }

    private static MusicTrack Opened(string file, bool loops)
    {
        var open = file.EndsWith(".ogg", StringComparison.Ordinal)
            ? OggVorbisBlocks.Open(Fixture.Open(file))
            : WavBlocks.Open(Fixture.Open(file));
        Assert.That(open.Refusal, Is.Null, "expected the file to open but it was refused");
        return MusicTrack.Of(Id, open.Blocks!, loops);
    }

    // The file's own samples, for a test to hold what the track gives to what the file holds.
    private static float[] TheFileOf(string file, bool whole = true)
    {
        var read = file.EndsWith(".ogg", StringComparison.Ordinal)
            ? OggVorbis.Read(Fixture.Open(file))
            : Wav.Read(Fixture.Open(file));
        if (whole)
        {
            Assert.That(read.Refusal, Is.Null, "expected the file to be read whole but it was refused");
            return read.Sound.Samples.ToArray();
        }

        // A track too long to keep whole: its first block alone, which is all a test of its first frames needs.
        var blocks = OggVorbisBlocks.Open(Fixture.Open(file)).Blocks!;
        using (blocks)
        {
            var first = new float[ISoundBlocks.BlockFrames * Mixer.Channels];
            blocks.Read(first);
            return first;
        }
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

    // The frames the track gives, up to <paramref name="frames"/> of them, waiting on the decoder as a voice
    // playing in real time would.
    private static float[] Played(MusicTrack track, int frames)
    {
        var played = new float[frames * Mixer.Channels];
        var written = 0;
        while (written < frames)
        {
            var ready = track.Ready(frames - written);
            if (ready.IsEmpty)
            {
                KeptWaiting(track);
                continue;
            }

            ready.CopyTo(played.AsSpan(written * Mixer.Channels));
            track.Taken(ready.Length / Mixer.Channels);
            written += ready.Length / Mixer.Channels;
        }

        return played;
    }

    // Reads the track to its end, or to <paramref name="upTo"/> frames, and gives back how many frames it
    // gave. The samples themselves are thrown away: this is how much of the track played, not what it was.
    private static int Drained(MusicTrack track, int upTo = int.MaxValue)
    {
        var frames = 0;
        while (frames < upTo && !track.Ended)
        {
            var ready = track.Ready(MusicTrack.RingFrames);
            if (ready.IsEmpty)
            {
                KeptWaiting(track);
                continue;
            }

            track.Taken(ready.Length / Mixer.Channels);
            frames += ready.Length / Mixer.Channels;
        }

        return frames;
    }

    // A test is not a frame: where a voice would mix silence and count a starved decoder, a test waits for
    // the decoding thread to catch up. A track that gives nothing for this long is a test that would
    // otherwise hang.
    private static void KeptWaiting(MusicTrack track)
    {
        Assert.That(track.Ended, Is.False, "the track ended with frames still to come");
        Assert.That(
            SpinWait.SpinUntil(() => !track.Ready(1).IsEmpty || track.Ended, DecodingPatience),
            Is.True,
            "the decoding thread gave no frames in time");
    }
}
