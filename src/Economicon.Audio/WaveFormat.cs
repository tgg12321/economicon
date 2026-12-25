// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Economicon.Audio;

/// <summary>
/// What a RIFF WAVE file's fmt chunk says its frames are, and how to turn those bytes into the mixer's
/// samples. The forms the engine reads, and why the boundary falls there, are in
/// work/engine-audio/progress.md, T2: 16-bit PCM and 32-bit float, mono or stereo.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct WaveFormat(ushort Tag, int Channels, int SampleRate, int Bits)
{
    /// <summary>A WAVE fmt chunk is this many bytes before any extension of it.</summary>
    public const int Bytes = 16;

    /// <summary>
    /// The longest fmt chunk the engine makes anything of: an extensible one carries 22 bytes more than a
    /// plain one, and no form the engine reads looks past them.
    /// </summary>
    public const int MostBytes = 40;

    // RIFF format tags (https://www.mmsp.ece.mcgill.ca/Documents/AudioFormats/WAVE/WAVE.html): the engine
    // reads the two uncompressed ones, and an extensible file whose SubFormat GUID begins with either.
    private const ushort Pcm = 0x0001;
    private const ushort Float = 0x0003;
    private const ushort Extensible = 0xFFFE;

    // The first two bytes of an extensible chunk's SubFormat GUID give the real format tag.
    private const int SubFormatAt = 24;

    // 16-bit PCM runs from -32768 to 32767, so dividing by 32768 puts the bottom of the range exactly at -1
    // and the top a step short of it, which is what SDL and every other reader does.
    private const float SixteenBitFullScale = 32_768f;

    // Rates a desktop sound file is plausibly recorded at. Outside this the file is far likelier to be
    // damaged than to be a recording, and a voice reading it would step through it absurdly fast or slow.
    private const int SlowestRate = 8_000;
    private const int FastestRate = 192_000;

    /// <summary>Bytes one frame of the file takes.</summary>
    public int BlockAlign => Channels * (Bits / 8);

    /// <summary>
    /// Reads <paramref name="chunk"/> as a fmt chunk, or gives the reason the engine will not read the file
    /// it came from, as a sentence for the caller that found the file to put a pack and a path on.
    /// </summary>
    public static string? ReasonItIsNotAFormatTheEngineReads(ReadOnlySpan<byte> chunk, out WaveFormat format)
    {
        format = default;
        if (chunk.Length < Bytes)
        {
            return $"its fmt chunk is {chunk.Length} bytes, fewer than the {Bytes} a WAVE format needs";
        }

        var tag = BinaryPrimitives.ReadUInt16LittleEndian(chunk);
        if (tag == Extensible)
        {
            if (chunk.Length < MostBytes)
            {
                return $"its fmt chunk says it is extensible but is {chunk.Length} bytes, fewer than the {MostBytes} that needs";
            }

            tag = BinaryPrimitives.ReadUInt16LittleEndian(chunk[SubFormatAt..]);
        }

        var channels = BinaryPrimitives.ReadUInt16LittleEndian(chunk[2..]);
        if (channels is 0 or > Mixer.Channels)
        {
            return $"it has {channels} channels, and the engine reads 1 or {Mixer.Channels}";
        }

        var rate = BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
        if (rate is < SlowestRate or > FastestRate)
        {
            return $"its sample rate is {rate.ToString(CultureInfo.InvariantCulture)} Hz, outside the {SlowestRate} to {FastestRate} the engine reads";
        }

        var bits = BinaryPrimitives.ReadUInt16LittleEndian(chunk[14..]);
        if ((tag, bits) is not ((Pcm, 16) or (Float, 32)))
        {
            return $"it is {bits}-bit in format {tag}, and the engine reads 16-bit PCM (format {Pcm}) and 32-bit float (format {Float})";
        }

        format = new WaveFormat(tag, channels, (int)rate, bits);
        return null;
    }

    /// <summary>
    /// Turns <paramref name="data"/>, a whole number of this format's frames, into interleaved samples at
    /// <see cref="Mixer.Channels"/> each. A mono file gives its one channel to both of the mixer's, so it is
    /// heard in the middle rather than only on the left.
    /// </summary>
    public void Spread(ReadOnlySpan<byte> data, Span<float> frames)
    {
        var count = data.Length / BlockAlign;
        for (var frame = 0; frame < count; frame++)
        {
            for (var channel = 0; channel < Mixer.Channels; channel++)
            {
                var from = (frame * Channels) + Math.Min(channel, Channels - 1);
                frames[(frame * Mixer.Channels) + channel] = Tag == Pcm
                    ? BinaryPrimitives.ReadInt16LittleEndian(data[(from * 2)..]) / SixteenBitFullScale
                    : BinaryPrimitives.ReadSingleLittleEndian(data[(from * 4)..]);
            }
        }
    }
}
