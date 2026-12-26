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

    // How much more a long track may hold than a short one, and how much more at its end than half way through:
    // one ring (256 KB), where the long track's samples are 23 MB. What any track holds besides its samples - its
    // ring, a decoded block, the decoder's own buffers - differs by machine (0.79 MB on Windows x64, 1.25 to
    // 1.41 MB on macOS ARM64), so a track is held to another on the same machine and not to a number of bytes.
    private const int MostBytesALongTrackAdds = MusicTrack.RingFrames * Mixer.Channels * sizeof(float);

    // How many times the two tracks are measured before the difference between them is believed. What is counted
    // is the whole process's memory, so something else of it that comes or goes between two readings is read as
    // a track's, which a loaded machine does now and then. A track that holds its samples holds them every time.
    private const int MostMeasurements = 5;

    // The last output frame of a 22,050 Hz file falls between two of the file's own frames, so the track
    // gives a frame or two fewer than the whole seconds it holds.
    private const int FramesOfSlack = 4;

    // How many output frames the rate conversion is held to the line between the file's own frames. Far
    // enough in that the pair of the file's frames has been carried on hundreds of times and the fraction
    // between them has taken hundreds of different values, so a conversion that happens to start right but
    // reads the file at the wrong speed, or holds each frame rather than interpolating, cannot pass
    // (goal.md, *Music streams*).
    private const int ConvertedFrames = 2_000;

    // A rate above the mixer's, so one output frame steps through more than one of the file's own frames and
    // the loop that pulls them is read as well: 88,200 Hz is 1.8375 of the mixer's frames to each of its own,
    // which is never a whole number of them.
    private const int FasterThanTheMixer = 88_200;

    // Frames of such a file: enough that the output frames asked for all fall inside it, rounded to the
    // block the reader gives at a time.
    private const int SourceFrames = ISoundBlocks.BlockFrames;

    // How far off the line a converted frame may be: the conversion carries its place in the file as a
    // double and rounds each frame to a float, so a frame is out by a sample's own last bits and no more.
    // Measured over both tests, every one of their 8,000 samples is inside a tenth of this; it is four
    // orders of magnitude under what holding a frame whole rather than interpolating costs (0.013 and 0.117
    // measured, work/engine-audio/progress.md, T14).
    private const float OffTheLine = 0.000001f;

    private static readonly NamespacedId Id = new("base:theme");

    // Long enough that a PC with every core busy still decodes a block, short enough that a track that will
    // never give another frame fails the test rather than hanging it.
    private static readonly TimeSpan DecodingPatience = TimeSpan.FromSeconds(60);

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
        // The short one loops, so both have given as many frames when they are measured.
        long shortHalfWay, shortAtTheEnd, halfWay, atTheEnd;
        var measurements = 0;
        do
        {
            (shortHalfWay, shortAtTheEnd) = HeldBy("chime.ogg", loops: true);
            (halfWay, atTheEnd) = HeldBy("tone-long.ogg", loops: false);
            measurements++;
        }
        while (measurements < MostMeasurements
            && Math.Max(Math.Max(halfWay - shortHalfWay, atTheEnd - shortAtTheEnd), atTheEnd - halfWay)
                >= MostBytesALongTrackAdds);

        Assert.Multiple(() =>
        {
            Assert.That(
                halfWay - shortHalfWay,
                Is.LessThan(MostBytesALongTrackAdds),
                $"half way through, the long track held {halfWay} bytes and the short one {shortHalfWay}, where "
                + $"the long one's samples are {TrackSampleBytes}");
            Assert.That(
                atTheEnd - shortAtTheEnd,
                Is.LessThan(MostBytesALongTrackAdds),
                $"at the end, the long track held {atTheEnd} bytes and the short one {shortAtTheEnd}, where the "
                + $"long one's samples are {TrackSampleBytes}");
            Assert.That(
                atTheEnd - halfWay,
                Is.LessThan(MostBytesALongTrackAdds),
                $"the long track held {halfWay} bytes half way through and {atTheEnd} at the end");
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
    public void Ready_OverATrackRecordedBelowTheMixersRate_FollowsTheLineBetweenTheFilesOwnFrames()
    {
        var (source, rate) = TheFirstFramesOf("tone-long.ogg");
        using var track = Opened("tone-long.ogg", loops: false);

        var played = Played(track, ConvertedFrames);

        Assert.That(
            played,
            Is.EqualTo(TheLineBetween(source, rate, ConvertedFrames)).AsCollection.Within(OffTheLine));
    }

    [Test]
    public void Ready_OverATrackRecordedAboveTheMixersRate_FollowsTheLineBetweenTheFilesOwnFrames()
    {
        var bytes = ToneAt(FasterThanTheMixer, SourceFrames);
        using var reading = Opened(bytes);
        var source = TheFramesOf(reading, SourceFrames);
        using var track = MusicTrack.Of(Id, Opened(bytes), loops: false);

        var played = Played(track, ConvertedFrames);

        Assert.That(
            played,
            Is.EqualTo(TheLineBetween(source, FasterThanTheMixer, ConvertedFrames))
                .AsCollection.Within(OffTheLine));
    }

    private static MusicTrack Opened(string file, bool loops)
    {
        var open = file.EndsWith(".ogg", StringComparison.Ordinal)
            ? OggVorbisBlocks.Open(Fixture.Open(file))
            : WavBlocks.Open(Fixture.Open(file));
        Assert.That(open.Refusal, Is.Null, "expected the file to open but it was refused");
        return MusicTrack.Of(Id, open.Blocks!, loops);
    }

    // A file a test wrote itself, for a rate no committed file was recorded at.
    private static ISoundBlocks Opened(byte[] bytes)
    {
        var open = WavBlocks.Open(new MemoryStream(bytes));
        Assert.That(open.Refusal, Is.Null, "expected the file to open but it was refused");
        return open.Blocks!;
    }

    // The file's own samples, for a test to hold what the track gives to what the file holds.
    private static float[] TheFileOf(string file)
    {
        var read = file.EndsWith(".ogg", StringComparison.Ordinal)
            ? OggVorbis.Read(Fixture.Open(file))
            : Wav.Read(Fixture.Open(file));
        Assert.That(read.Refusal, Is.Null, "expected the file to be read whole but it was refused");
        return read.Sound.Samples.ToArray();
    }

    // The line a track is read along: output frame n falls n steps of the file's own rate over the mixer's
    // into the file, between the pair of the file's frames it lands between. This is the whole of what the
    // rate conversion owes a caller, written out from the file's own samples rather than from its code.
    private static float[] TheLineBetween(float[] source, int rate, int frames)
    {
        var step = rate / (double)Mixer.SampleRate;
        Assert.That(
            ((frames - 1) * step) + 1,
            Is.LessThan(source.Length / Mixer.Channels),
            "the file does not hold the frames the output asked for");

        var line = new float[frames * Mixer.Channels];
        for (var frame = 0; frame < frames; frame++)
        {
            var at = frame * step;
            var before = (int)at;
            var fraction = at - before;
            for (var channel = 0; channel < Mixer.Channels; channel++)
            {
                var previous = source[(before * Mixer.Channels) + channel];
                var next = source[((before + 1) * Mixer.Channels) + channel];
                line[(frame * Mixer.Channels) + channel] = (float)(previous + ((next - previous) * fraction));
            }
        }

        return line;
    }

    // A stereo tone at <paramref name="rate"/> whose every frame differs from the one before it by far more
    // than the tolerance, so a frame held whole rather than interpolated towards the next is a failure: 20
    // frames to the cycle on the left and 13 on the right, which never give the two channels the same number.
    private static byte[] ToneAt(int rate, int frames)
    {
        var values = new short[frames * Mixer.Channels];
        for (var frame = 0; frame < frames; frame++)
        {
            values[frame * Mixer.Channels] = (short)(short.MaxValue / 2 * Math.Sin(frame * (Math.Tau / 20)));
            values[(frame * Mixer.Channels) + 1] =
                (short)(short.MaxValue / 2 * Math.Sin(frame * (Math.Tau / 13)));
        }

        return WaveFile.Of(channels: 2, bits: 16, WaveFile.Pcm, WaveFile.Sixteen(values), rate);
    }

    // The file's own frames, read the way a track reads them, for a test to hold what came out of the rate
    // conversion to what went into it.
    private static float[] TheFramesOf(ISoundBlocks blocks, int frames)
    {
        var all = new float[frames * Mixer.Channels];
        var block = new float[ISoundBlocks.BlockFrames * Mixer.Channels];
        var written = 0;
        int read;
        while (written < frames && (read = blocks.Read(block)) > 0)
        {
            read = Math.Min(read, frames - written);
            block.AsSpan(0, read * Mixer.Channels).CopyTo(all.AsSpan(written * Mixer.Channels));
            written += read;
        }

        Assert.That(written, Is.EqualTo(frames), "expected the file to hold the frames the test reads");
        return all;
    }

    // A file too long to be read whole: its first block of frames, and the rate it was recorded at.
    private static (float[] Source, int Rate) TheFirstFramesOf(string file)
    {
        using var blocks = OggVorbisBlocks.Open(Fixture.Open(file)).Blocks!;
        return (TheFramesOf(blocks, ISoundBlocks.BlockFrames), blocks.SampleRate);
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
    // What a track holds after half of the long track's frames and after all of them, over what was held before
    // it was opened.
    private static (long HalfWay, long AtTheEnd) HeldBy(string file, bool loops)
    {
        var atRest = GC.GetTotalMemory(forceFullCollection: true);
        using var track = Opened(file, loops);
        Drained(track, upTo: TrackFrames / 2);
        var halfWay = GC.GetTotalMemory(forceFullCollection: true) - atRest;
        Drained(track, upTo: (TrackFrames / 2) - FramesOfSlack - MusicTrack.RingFrames);
        var atTheEnd = GC.GetTotalMemory(forceFullCollection: true) - atRest;
        TestContext.Out.WriteLine($"{file}: {halfWay} bytes half way, {atTheEnd} at the end");
        return (halfWay, atTheEnd);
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
