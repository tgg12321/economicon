// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>
/// Reading a track out of a pack a block of frames at a time, which is what lets music play from a file the
/// engine never holds whole (goal.md, *Music streams*; work/engine-audio/progress.md, T5).
/// </summary>
// The bytes held are measured from this thread's own total allocation, so nothing else may run beside it.
[NonParallelizable]
internal sealed class OggVorbisBlocksTests
{
    // The committed track: 60 seconds of 22,050 Hz mono, 77 KB packed, which is 10.6 MB of samples at the
    // mixer's two channels and far past any block the decoder holds.
    private const string Track = "audio/base/tone-long.ogg";
    private const int TrackFrames = 60 * 22_050;
    private const int TrackSampleBytes = TrackFrames * Mixer.Channels * sizeof(float);

    // What the decoder may hold at once: the decoder's own block, the one this test reads into, and what the
    // file stream buffers. Ten blocks is comfortably past all three and still a thirtieth of the samples the
    // track becomes, so a decoder that held the track rather than a block of it could not pass.
    private const int MostBytesHeld = 10 * ISoundBlocks.BlockFrames * Mixer.Channels * sizeof(float);

    // Where the held bytes are measured part-way through, so a decoder that holds the whole track while it
    // reads and lets go at the end is caught as well as one that never lets go.
    private const int PartWayThrough = TrackFrames / 2;

    [Test]
    public void Read_OverATrackFarLongerThanItsBlock_GivesEveryFrameTheFileDeclares()
    {
        using var packs = new AudioPacks();
        packs.Write("base", defs: null, (Track, Fixture.Bytes("tone-long.ogg")));
        using var set = packs.Open("base");
        using var opened = Found(set).OpenRead(Track);
        using var blocks = Opened(opened.Stream!);

        var read = ReadToTheEnd(blocks);

        Assert.Multiple(() =>
        {
            Assert.That(blocks.Frames, Is.EqualTo(TrackFrames));
            Assert.That(read, Is.EqualTo(TrackFrames));
        });
    }

    [Test]
    public void Read_OverATrackFarLongerThanItsBlock_HoldsItsBlockRatherThanTheTrack()
    {
        using var packs = new AudioPacks();
        packs.Write("base", defs: null, (Track, Fixture.Bytes("tone-long.ogg")));
        using var set = packs.Open("base");
        using var opened = Found(set).OpenRead(Track);
        using var blocks = Opened(opened.Stream!);
        var block = new float[ISoundBlocks.BlockFrames * Mixer.Channels];
        var atRest = GC.GetTotalMemory(forceFullCollection: true);

        var halfWay = HeldAfterReading(blocks, block, PartWayThrough) - atRest;
        var atTheEnd = HeldAfterReading(blocks, block, TrackFrames) - atRest;

        Assert.Multiple(() =>
        {
            Assert.That(
                halfWay,
                Is.LessThan(MostBytesHeld),
                $"half way through the track the decoder held {halfWay} bytes, where its samples are {TrackSampleBytes}");
            Assert.That(
                atTheEnd,
                Is.LessThan(MostBytesHeld),
                $"at the end of the track the decoder held {atTheEnd} bytes, where its samples are {TrackSampleBytes}");
        });
    }

    [Test]
    public void Restart_AfterReadingPartOfATrack_GivesItsFirstFramesAgain()
    {
        using var blocks = Opened(Fixture.Open("chime.ogg"));
        var first = new float[8 * Mixer.Channels];
        blocks.Read(first);
        blocks.Read(new float[ISoundBlocks.BlockFrames * Mixer.Channels]);

        blocks.Restart();
        var again = new float[8 * Mixer.Channels];
        blocks.Read(again);

        Assert.That(again, Is.EqualTo(first).AsCollection);
    }

    // One block at a time into one buffer, which is how a music voice will read a track, and gives back the
    // frames the file held.
    private static int ReadToTheEnd(ISoundBlocks blocks)
    {
        var block = new float[ISoundBlocks.BlockFrames * Mixer.Channels];
        var frames = 0;
        int read;
        while ((read = blocks.Read(block)) > 0)
        {
            frames += read;
        }

        return frames;
    }

    // Reads on until the track has given <paramref name="upTo"/> frames or ended, then says what the heap
    // holds. The collection is forced, so what is left is what the decoder is still holding rather than what
    // it allocated on the way.
    private static long HeldAfterReading(ISoundBlocks blocks, float[] block, int upTo)
    {
        var frames = 0;
        int read;
        while (frames < upTo && (read = blocks.Read(block)) > 0)
        {
            frames += read;
        }

        return GC.GetTotalMemory(forceFullCollection: true);
    }

    private static ContentPack Found(PackSet set)
    {
        var found = set.Lookup.Find(Track);
        Assert.That(found.Error, Is.Null, "expected the pack to hold the track but it did not");
        return found.File!.Value.Pack;
    }

    private static ISoundBlocks Opened(Stream file)
    {
        var open = OggVorbisBlocks.Open(file);
        Assert.That(open.Refusal, Is.Null, "expected the track to open but it was refused");
        return open.Blocks!;
    }
}
