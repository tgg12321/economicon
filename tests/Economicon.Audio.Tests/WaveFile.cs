// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Text;

namespace Economicon.Audio.Tests;

/// <summary>
/// Writes the WAVE bytes a test wants read, so a test states the bytes it expects the reader to make sense
/// of rather than leaning on the reader's own code for them.
/// </summary>
internal static class WaveFile
{
    /// <summary>RIFF's format tag for integer PCM samples.</summary>
    public const ushort Pcm = 0x0001;

    /// <summary>RIFF's format tag for IEEE float samples.</summary>
    public const ushort Float = 0x0003;

    /// <summary>A WAVE file of one fmt chunk, any chunks the test asks for between it and the data, and
    /// the data, recorded at <paramref name="rate"/>.</summary>
    public static byte[] Of(
        ushort channels,
        ushort bits,
        ushort format,
        byte[] data,
        int rate = Mixer.SampleRate,
        params (string Id, byte[] Bytes)[] between)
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
        writing.Write(rate);
        writing.Write(rate * blockAlign);
        writing.Write(blockAlign);
        writing.Write(bits);
        foreach (var (id, bytes) in between)
        {
            writing.Write(Encoding.ASCII.GetBytes(id));
            writing.Write(bytes.Length);
            writing.Write(bytes);
            if (bytes.Length % 2 == 1)
            {
                // A chunk's data is padded to an even length, so the next chunk starts on a word boundary.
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

    /// <summary>A sixteen-bit stereo PCM file of <paramref name="values"/>, left and right in turn.</summary>
    public static byte[] Stereo(params short[] values) => Of(channels: 2, bits: 16, Pcm, Sixteen(values));

    /// <summary>Sixteen-bit samples, little-endian, as a data chunk's bytes.</summary>
    public static byte[] Sixteen(short[] values)
    {
        var bytes = new byte[values.Length * 2];
        for (var value = 0; value < values.Length; value++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(value * 2), values[value]);
        }

        return bytes;
    }
}
