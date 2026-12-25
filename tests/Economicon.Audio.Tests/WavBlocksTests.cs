// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>
/// Reading a WAVE file forwards a block of frames at a time, and starting it again, which is what lets a
/// music track loop with no gap whichever format it is in (work/engine-audio/progress.md, T6).
/// </summary>
internal sealed class WavBlocksTests
{
    // Longer than one block and not a whole number of them, so the last read is a part block and the block
    // boundary falls in the middle of the file rather than at its end.
    private const int Frames = (ISoundBlocks.BlockFrames * 2) + 777;

    [Test]
    public void Read_OverAFileLongerThanOneBlock_GivesTheSameSamplesAsTheWholeFileRead()
    {
        var bytes = Ramp(Frames);
        var whole = Wav.Read(new MemoryStream(bytes)).Sound.Samples.ToArray();
        using var blocks = Opened(bytes);

        var read = ToTheEnd(blocks, Frames);

        Assert.Multiple(() =>
        {
            Assert.That(blocks.Frames, Is.EqualTo(Frames));
            Assert.That(read, Is.EqualTo(whole).AsCollection);
        });
    }

    [Test]
    public void Read_PastTheEndOfTheFile_GivesNoFrames()
    {
        using var blocks = Opened(Ramp(Frames));
        ToTheEnd(blocks, Frames);

        Assert.That(blocks.Read(new float[Mixer.Channels]), Is.Zero);
    }

    [Test]
    public void Restart_AfterReadingPartOfTheFile_GivesItsFirstFramesAgain()
    {
        using var blocks = Opened(Ramp(Frames));
        var first = new float[8 * Mixer.Channels];
        blocks.Read(first);
        blocks.Read(new float[ISoundBlocks.BlockFrames * Mixer.Channels]);

        blocks.Restart();
        var again = new float[8 * Mixer.Channels];
        blocks.Read(again);

        Assert.That(again, Is.EqualTo(first).AsCollection);
    }

    [Test]
    public void Restart_AtTheEndOfTheFile_GivesTheWholeFileAgain()
    {
        using var blocks = Opened(Ramp(Frames));
        var first = ToTheEnd(blocks, Frames);

        blocks.Restart();

        Assert.That(ToTheEnd(blocks, Frames), Is.EqualTo(first).AsCollection);
    }

    [Test]
    public void Open_OfAFileItRefuses_ClosesTheStreamItWasGiven()
    {
        var stream = new MemoryStream("not a sound at all"u8.ToArray());

        var open = WavBlocks.Open(stream);

        Assert.Multiple(() =>
        {
            Assert.That(open.Refusal, Is.Not.Null);
            Assert.That(stream.CanRead, Is.False, "a refused file left its handle open");
        });
    }

    // A file whose every frame differs from every other, so a reader that gave the wrong frames - one block
    // twice, or a frame skipped at a block boundary - cannot pass by chance.
    private static byte[] Ramp(int frames)
    {
        var values = new short[frames * 2];
        for (var frame = 0; frame < frames; frame++)
        {
            values[frame * 2] = (short)(frame % short.MaxValue);
            values[(frame * 2) + 1] = (short)-(frame % short.MaxValue);
        }

        return WaveFile.Stereo(values);
    }

    // Every frame of the file, read a block at a time into one buffer, as a music track reads it.
    private static float[] ToTheEnd(ISoundBlocks blocks, int frames)
    {
        var all = new float[frames * Mixer.Channels];
        var block = new float[ISoundBlocks.BlockFrames * Mixer.Channels];
        var written = 0;
        int read;
        while (written < frames && (read = blocks.Read(block)) > 0)
        {
            block.AsSpan(0, read * Mixer.Channels).CopyTo(all.AsSpan(written * Mixer.Channels));
            written += read;
        }

        Assert.That(written, Is.EqualTo(frames), "expected the reader to give every frame of the file");
        return all;
    }

    private static ISoundBlocks Opened(byte[] bytes)
    {
        var open = WavBlocks.Open(new MemoryStream(bytes));
        Assert.That(open.Refusal, Is.Null, "expected the file to open but it was refused");
        return open.Blocks!;
    }
}
