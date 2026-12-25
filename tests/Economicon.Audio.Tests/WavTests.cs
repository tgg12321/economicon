// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>
/// The WAVE forms the engine reads, and the message a form outside that boundary is refused with
/// (work/engine-audio/progress.md, T2). The committed file was written by Python's own <c>wave</c> module,
/// so the reader is held to another writer's bytes rather than to its own.
/// </summary>
internal sealed class WavTests
{
    // The committed file's six frames as 16-bit values, left then right. 32767 and -32768 are the ends of
    // the 16-bit range, so the file covers full scale both ways and the asymmetry between them.
    private static readonly float[] StepsSamples =
    [
        0f, 0f,
        16384f / 32768f, -16384f / 32768f,
        32767f / 32768f, -32768f / 32768f,
        -16384f / 32768f, 16384f / 32768f,
        8192f / 32768f, -8192f / 32768f,
        1f / 32768f, -1f / 32768f,
    ];

    [Test]
    public void Read_OfACommittedSixteenBitStereoFile_GivesItsSamplesAndItsRate()
    {
        var read = Read(File.ReadAllBytes(Path.Combine(TestContext.CurrentContext.TestDirectory, "sounds", "steps.wav")));

        Assert.Multiple(() =>
        {
            Assert.That(read.Refusal, Is.Null);
            Assert.That(read.Sound.SampleRate, Is.EqualTo(48_000));
            Assert.That(read.Sound.Samples.ToArray(), Is.EqualTo(StepsSamples).AsCollection);
        });
    }

    [Test]
    public void Read_OfAMonoFile_GivesTheSameSampleInBothChannels()
    {
        var read = Read(WaveFile.Of(channels: 1, bits: 16, Pcm, WaveFile.Sixteen([4096, -4096])));

        Assert.That(read.Sound.Samples.ToArray(), Is.EqualTo(new[] { 0.125f, 0.125f, -0.125f, -0.125f }).AsCollection);
    }

    [Test]
    public void Read_OfAThirtyTwoBitFloatFile_GivesItsSamplesAsTheyWereWritten()
    {
        var read = Read(WaveFile.Of(channels: 2, bits: 32, Float, Floats([0.25f, -0.75f, 1f, -1f])));

        Assert.That(read.Sound.Samples.ToArray(), Is.EqualTo(new[] { 0.25f, -0.75f, 1f, -1f }).AsCollection);
    }

    [Test]
    public void Read_OfAnExtensibleFileWhoseSubFormatIsPcm_ReadsItAsPcm()
    {
        var read = Read(Extensible(subFormat: Pcm, WaveFile.Sixteen([16384, -16384])));

        Assert.Multiple(() =>
        {
            Assert.That(read.Refusal, Is.Null);
            Assert.That(read.Sound.Samples.ToArray(), Is.EqualTo(new[] { 0.5f, -0.5f }).AsCollection);
        });
    }

    [Test]
    public void Read_OfAFileWithAChunkBetweenFormatAndData_SkipsThatChunk()
    {
        var read = Read(WaveFile.Of(channels: 2, bits: 16, Pcm, WaveFile.Sixteen([16384, -16384]), between: ("LIST", [1, 2, 3])));

        Assert.Multiple(() =>
        {
            Assert.That(read.Refusal, Is.Null);
            Assert.That(read.Sound.Samples.ToArray(), Is.EqualTo(new[] { 0.5f, -0.5f }).AsCollection);
        });
    }

    [Test]
    public void Read_OfBytesThatAreNotRiffAtAll_IsRefusedSayingSo()
    {
        var read = Read("not a sound at all"u8);

        Assert.Multiple(() =>
        {
            Assert.That(read.Refusal, Does.Contain("RIFF"));
            Assert.That(read.Sound.Samples.Length, Is.Zero);
        });
    }

    [Test]
    public void Read_OfAnEmptyFile_IsRefusedRatherThanRead()
    {
        var read = Read([]);

        Assert.That(read.Refusal, Is.Not.Null);
    }

    [Test]
    public void Read_OfARiffFileThatIsNotWave_IsRefusedNamingTheFormItHolds()
    {
        var bytes = WaveFile.Of(channels: 2, bits: 16, Pcm, WaveFile.Sixteen([0, 0]));
        "AVI "u8.CopyTo(bytes.AsSpan(8));

        Assert.That(Read(bytes).Refusal, Does.Contain("AVI").And.Contain("WAVE"));
    }

    [TestCase((ushort)8, "8-bit")]
    [TestCase((ushort)24, "24-bit")]
    public void Read_OfAPcmFileOfABitDepthTheEngineDoesNotRead_IsRefusedNamingTheDepthAndWhatIsRead(
        ushort bits, string named)
    {
        var read = Read(WaveFile.Of(channels: 2, bits: bits, Pcm, new byte[bits / 8 * 2]));

        Assert.Multiple(() =>
        {
            Assert.That(read.Refusal, Does.Contain(named).And.Contain("16-bit"));
            Assert.That(read.Sound.Samples.Length, Is.Zero);
        });
    }

    [Test]
    public void Read_OfAFormatTheEngineDoesNotRead_IsRefusedNamingTheFormatNumber()
    {
        const ushort aLaw = 6;

        Assert.That(Read(WaveFile.Of(channels: 2, bits: 16, aLaw, WaveFile.Sixteen([0, 0]))).Refusal, Does.Contain("6"));
    }

    [TestCase((ushort)0)]
    [TestCase((ushort)3)]
    public void Read_OfAFileWithAChannelCountTheMixerCannotTake_IsRefusedNamingTheCount(ushort channels)
    {
        var read = Read(WaveFile.Of(channels, bits: 16, Pcm, new byte[channels * 2]));

        Assert.That(read.Refusal, Does.Contain(channels.ToString()).And.Contain("channel"));
    }

    [TestCase(0u)]
    [TestCase(1_000u)]
    [TestCase(400_000u)]
    public void Read_OfAFileAtASampleRateOutsideTheEnginesRange_IsRefusedNamingTheRate(uint rate)
    {
        var bytes = WaveFile.Of(channels: 2, bits: 16, Pcm, WaveFile.Sixteen([0, 0]));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(24), rate);

        Assert.That(Read(bytes).Refusal, Does.Contain(rate.ToString()));
    }

    [Test]
    public void Read_OfAFileWhoseDataChunkIsCutShort_IsRefusedRatherThanReadToTheBytesThatAreThere()
    {
        var bytes = WaveFile.Of(channels: 2, bits: 16, Pcm, WaveFile.Sixteen([16384, -16384]));

        var read = Read(bytes.AsSpan(0, bytes.Length - 2));

        Assert.Multiple(() =>
        {
            Assert.That(read.Refusal, Is.Not.Null);
            Assert.That(read.Sound.Samples.Length, Is.Zero);
        });
    }

    [Test]
    public void Read_OfAFileWithNoDataChunk_IsRefusedSayingThereIsNone()
    {
        var bytes = WaveFile.Of(channels: 2, bits: 16, Pcm, WaveFile.Sixteen([16384, -16384]));

        // Only the RIFF header and the fmt chunk: 12 + 8 + 16 bytes.
        Assert.That(Read(bytes.AsSpan(0, 36)).Refusal, Does.Contain("data"));
    }

    [Test]
    public void Read_OfAFileWhoseDataIsNotAWholeNumberOfFrames_IsRefusedSayingSo()
    {
        var read = Read(WaveFile.Of(channels: 2, bits: 16, Pcm, [1, 2, 3, 4, 5, 6]));

        Assert.That(read.Refusal, Is.Not.Null);
    }

    [Test]
    public void Read_OfAFileLongerThanASoundIsKeptWholeFor_IsRefusedSayingHowLongItIs()
    {
        var frames = ISoundBlocks.MostFramesKeptWhole + 1;

        var read = Read(WaveFile.Of(channels: 1, bits: 16, Pcm, new byte[frames * 2]));

        Assert.Multiple(() =>
        {
            Assert.That(read.Refusal, Does.Contain(frames.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            Assert.That(read.Sound.Samples.Length, Is.Zero);
        });
    }

    private const ushort Pcm = WaveFile.Pcm;
    private const ushort Float = WaveFile.Float;

    // The file read as a pack hands it over: a stream open for reading forwards, which is how both the
    // whole-sound reader and the block reader take a file (work/engine-audio/progress.md, T6).
    private static SoundRead Read(ReadOnlySpan<byte> bytes) => Wav.Read(new MemoryStream(bytes.ToArray()));

    // The same file with the 40-byte extensible fmt chunk: the format is 0xFFFE and the real format is the
    // first two bytes of the SubFormat GUID (work/engine-audio/progress.md, T2).
    private static byte[] Floats(float[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (var value = 0; value < values.Length; value++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(value * 4), values[value]);
        }

        return bytes;
    }

    private static byte[] Extensible(ushort subFormat, byte[] data)
    {
        using var file = new MemoryStream();
        using var writing = new BinaryWriter(file);

        writing.Write("RIFF"u8);
        writing.Write(0);
        writing.Write("WAVE"u8);
        writing.Write("fmt "u8);
        writing.Write(40);
        writing.Write((ushort)0xFFFE);
        writing.Write((ushort)2);
        writing.Write(48_000);
        writing.Write(48_000 * 4);
        writing.Write((ushort)4);
        writing.Write((ushort)16);
        writing.Write((ushort)22);
        writing.Write((ushort)16);
        writing.Write(0x4);
        writing.Write(subFormat);
        writing.Write(new byte[14]);
        writing.Write("data"u8);
        writing.Write(data.Length);
        writing.Write(data);
        writing.Flush();

        var all = file.ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(all.AsSpan(4), all.Length - 8);
        return all;
    }
}
