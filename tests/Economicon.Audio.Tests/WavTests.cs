// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Text;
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
        var read = Wav.Read(File.ReadAllBytes(Path.Combine(TestContext.CurrentContext.TestDirectory, "sounds", "steps.wav")));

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
        var read = Wav.Read(Wave(channels: 1, bits: 16, Pcm, Sixteen([4096, -4096])));

        Assert.That(read.Sound.Samples.ToArray(), Is.EqualTo(new[] { 0.125f, 0.125f, -0.125f, -0.125f }).AsCollection);
    }

    [Test]
    public void Read_OfAThirtyTwoBitFloatFile_GivesItsSamplesAsTheyWereWritten()
    {
        var read = Wav.Read(Wave(channels: 2, bits: 32, Float, Floats([0.25f, -0.75f, 1f, -1f])));

        Assert.That(read.Sound.Samples.ToArray(), Is.EqualTo(new[] { 0.25f, -0.75f, 1f, -1f }).AsCollection);
    }

    [Test]
    public void Read_OfAnExtensibleFileWhoseSubFormatIsPcm_ReadsItAsPcm()
    {
        var read = Wav.Read(Extensible(subFormat: Pcm, Sixteen([16384, -16384])));

        Assert.Multiple(() =>
        {
            Assert.That(read.Refusal, Is.Null);
            Assert.That(read.Sound.Samples.ToArray(), Is.EqualTo(new[] { 0.5f, -0.5f }).AsCollection);
        });
    }

    [Test]
    public void Read_OfAFileWithAChunkBetweenFormatAndData_SkipsThatChunk()
    {
        var read = Wav.Read(Wave(channels: 2, bits: 16, Pcm, Sixteen([16384, -16384]), ("LIST", [1, 2, 3])));

        Assert.Multiple(() =>
        {
            Assert.That(read.Refusal, Is.Null);
            Assert.That(read.Sound.Samples.ToArray(), Is.EqualTo(new[] { 0.5f, -0.5f }).AsCollection);
        });
    }

    [Test]
    public void Read_OfBytesThatAreNotRiffAtAll_IsRefusedSayingSo()
    {
        var read = Wav.Read("not a sound at all"u8);

        Assert.Multiple(() =>
        {
            Assert.That(read.Refusal, Does.Contain("RIFF"));
            Assert.That(read.Sound.Samples.Length, Is.Zero);
        });
    }

    [Test]
    public void Read_OfAnEmptyFile_IsRefusedRatherThanRead()
    {
        var read = Wav.Read([]);

        Assert.That(read.Refusal, Is.Not.Null);
    }

    [Test]
    public void Read_OfARiffFileThatIsNotWave_IsRefusedNamingTheFormItHolds()
    {
        var bytes = Wave(channels: 2, bits: 16, Pcm, Sixteen([0, 0]));
        "AVI "u8.CopyTo(bytes.AsSpan(8));

        Assert.That(Wav.Read(bytes).Refusal, Does.Contain("AVI").And.Contain("WAVE"));
    }

    [TestCase((ushort)8, "8-bit")]
    [TestCase((ushort)24, "24-bit")]
    public void Read_OfAPcmFileOfABitDepthTheEngineDoesNotRead_IsRefusedNamingTheDepthAndWhatIsRead(
        ushort bits, string named)
    {
        var read = Wav.Read(Wave(channels: 2, bits: bits, Pcm, new byte[bits / 8 * 2]));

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

        Assert.That(Wav.Read(Wave(channels: 2, bits: 16, aLaw, Sixteen([0, 0]))).Refusal, Does.Contain("6"));
    }

    [TestCase((ushort)0)]
    [TestCase((ushort)3)]
    public void Read_OfAFileWithAChannelCountTheMixerCannotTake_IsRefusedNamingTheCount(ushort channels)
    {
        var read = Wav.Read(Wave(channels, bits: 16, Pcm, new byte[channels * 2]));

        Assert.That(read.Refusal, Does.Contain(channels.ToString()).And.Contain("channel"));
    }

    [TestCase(0u)]
    [TestCase(1_000u)]
    [TestCase(400_000u)]
    public void Read_OfAFileAtASampleRateOutsideTheEnginesRange_IsRefusedNamingTheRate(uint rate)
    {
        var bytes = Wave(channels: 2, bits: 16, Pcm, Sixteen([0, 0]));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(24), rate);

        Assert.That(Wav.Read(bytes).Refusal, Does.Contain(rate.ToString()));
    }

    [Test]
    public void Read_OfAFileWhoseDataChunkIsCutShort_IsRefusedRatherThanReadToTheBytesThatAreThere()
    {
        var bytes = Wave(channels: 2, bits: 16, Pcm, Sixteen([16384, -16384]));

        var read = Wav.Read(bytes.AsSpan(0, bytes.Length - 2));

        Assert.Multiple(() =>
        {
            Assert.That(read.Refusal, Is.Not.Null);
            Assert.That(read.Sound.Samples.Length, Is.Zero);
        });
    }

    [Test]
    public void Read_OfAFileWithNoDataChunk_IsRefusedSayingThereIsNone()
    {
        var bytes = Wave(channels: 2, bits: 16, Pcm, Sixteen([16384, -16384]));

        // Only the RIFF header and the fmt chunk: 12 + 8 + 16 bytes.
        Assert.That(Wav.Read(bytes.AsSpan(0, 36)).Refusal, Does.Contain("data"));
    }

    [Test]
    public void Read_OfAFileWhoseDataIsNotAWholeNumberOfFrames_IsRefusedSayingSo()
    {
        var read = Wav.Read(Wave(channels: 2, bits: 16, Pcm, [1, 2, 3, 4, 5, 6]));

        Assert.That(read.Refusal, Is.Not.Null);
    }

    private const ushort Pcm = 1;
    private const ushort Float = 3;

    private static byte[] Sixteen(short[] values)
    {
        var bytes = new byte[values.Length * 2];
        for (var value = 0; value < values.Length; value++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(value * 2), values[value]);
        }

        return bytes;
    }

    private static byte[] Floats(float[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (var value = 0; value < values.Length; value++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(value * 4), values[value]);
        }

        return bytes;
    }

    // A WAVE file of one fmt chunk, any chunks the test asks for, and the data, written here rather than by
    // the reader's own code so the test states the bytes it expects the reader to make sense of.
    private static byte[] Wave(
        ushort channels, ushort bits, ushort format, byte[] data, params (string Id, byte[] Bytes)[] between)
    {
        using var file = new MemoryStream();
        using var writing = new BinaryWriter(file);
        var blockAlign = (ushort)(channels * (bits / 8));

        writing.Write("RIFF"u8);
        writing.Write(0); // Filled in below, once the length is known.
        writing.Write("WAVE"u8);
        writing.Write("fmt "u8);
        writing.Write(16);
        writing.Write(format);
        writing.Write(channels);
        writing.Write(48_000);
        writing.Write(48_000 * blockAlign);
        writing.Write(blockAlign);
        writing.Write(bits);
        foreach (var (id, bytes) in between)
        {
            writing.Write(Encoding.ASCII.GetBytes(id));
            writing.Write(bytes.Length);
            writing.Write(bytes);
            if (bytes.Length % 2 == 1)
            {
                writing.Write((byte)0);
            }
        }

        writing.Write("data"u8);
        writing.Write(data.Length);
        writing.Write(data);
        writing.Flush();

        var all = file.ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(all.AsSpan(4), all.Length - 8);
        return all;
    }

    // The same file with the 40-byte extensible fmt chunk: the format is 0xFFFE and the real format is the
    // first two bytes of the SubFormat GUID (work/engine-audio/progress.md, T2).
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
