// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Economicon.Audio;

/// <summary>
/// Reads a RIFF WAVE file's frames into <see cref="Sound"/>. The forms the engine reads, and why the
/// boundary falls there, are in work/engine-audio/progress.md, T2: 16-bit PCM and 32-bit float, mono or
/// stereo. Anything else comes back as a refusal naming what was wrong, for the caller to put a pack and a
/// file on.
/// </summary>
internal static class Wav
{
    // RIFF format tags (https://www.mmsp.ece.mcgill.ca/Documents/AudioFormats/WAVE/WAVE.html): the engine
    // reads the two uncompressed ones, and an extensible file whose SubFormat GUID begins with either.
    private const ushort Pcm = 0x0001;
    private const ushort Float = 0x0003;
    private const ushort Extensible = 0xFFFE;

    // A WAVE fmt chunk is 16 bytes before its extension, and an extensible one carries 22 bytes more, of
    // which the first two of the SubFormat GUID (at offset 24) give the real format tag.
    private const int FormatBytes = 16;
    private const int ExtensibleFormatBytes = 40;
    private const int SubFormatAt = 24;

    // 16-bit PCM runs from -32768 to 32767, so dividing by 32768 puts the bottom of the range exactly at -1
    // and the top a step short of it, which is what SDL and every other reader does.
    private const float SixteenBitFullScale = 32_768f;

    // Rates a desktop sound file is plausibly recorded at. Outside this the file is far likelier to be
    // damaged than to be a recording, and a voice reading it would step through it absurdly fast or slow.
    private const int SlowestRate = 8_000;
    private const int FastestRate = 192_000;

    /// <summary>
    /// The sound <paramref name="bytes"/> holds, or the reason the engine will not read it. A refusal
    /// leaves <see cref="SoundRead.Sound"/> empty, so nothing half-read is ever played.
    /// </summary>
    public static SoundRead Read(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 12 || !bytes[..4].SequenceEqual("RIFF"u8))
        {
            return SoundRead.Refused("it does not begin with a RIFF header");
        }

        if (!bytes[8..12].SequenceEqual("WAVE"u8))
        {
            return SoundRead.Refused($"its RIFF form is '{Readable(bytes[8..12])}', not WAVE");
        }

        var format = default(WaveFormat);
        var at = 12;
        while (at + 8 <= bytes.Length)
        {
            var id = bytes.Slice(at, 4);
            var length = BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(at + 4, 4));
            if (length < 0 || at + 8 + length > bytes.Length)
            {
                return SoundRead.Refused(
                    $"its '{Readable(id)}' chunk says it is {length} bytes, which the file does not hold");
            }

            var chunk = bytes.Slice(at + 8, length);
            if (id.SequenceEqual("fmt "u8))
            {
                var read = FormatOf(chunk);
                if (read.Refusal is { } wrong)
                {
                    return SoundRead.Refused(wrong);
                }

                format = read.Format;
            }
            else if (id.SequenceEqual("data"u8))
            {
                return format.BlockAlign == 0
                    ? SoundRead.Refused("its data chunk comes before its fmt chunk")
                    : SamplesOf(chunk, format);
            }

            // A chunk's data is padded to an even length, so the next chunk starts on a word boundary.
            at += 8 + length + (length % 2);
        }

        return SoundRead.Refused("it holds no data chunk");
    }

    private static FormatRead FormatOf(ReadOnlySpan<byte> chunk)
    {
        if (chunk.Length < FormatBytes)
        {
            return FormatRead.Refused(
                $"its fmt chunk is {chunk.Length} bytes, fewer than the {FormatBytes} a WAVE format needs");
        }

        var tag = BinaryPrimitives.ReadUInt16LittleEndian(chunk);
        if (tag == Extensible)
        {
            if (chunk.Length < ExtensibleFormatBytes)
            {
                return FormatRead.Refused(
                    $"its fmt chunk says it is extensible but is {chunk.Length} bytes, fewer than the {ExtensibleFormatBytes} that needs");
            }

            tag = BinaryPrimitives.ReadUInt16LittleEndian(chunk[SubFormatAt..]);
        }

        var channels = BinaryPrimitives.ReadUInt16LittleEndian(chunk[2..]);
        if (channels is 0 or > Mixer.Channels)
        {
            return FormatRead.Refused(
                $"it has {channels} channels, and the engine reads 1 or {Mixer.Channels}");
        }

        var rate = BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
        if (rate is < SlowestRate or > FastestRate)
        {
            return FormatRead.Refused(
                $"its sample rate is {rate.ToString(CultureInfo.InvariantCulture)} Hz, outside the {SlowestRate} to {FastestRate} the engine reads");
        }

        var bits = BinaryPrimitives.ReadUInt16LittleEndian(chunk[14..]);
        if ((tag, bits) is not ((Pcm, 16) or (Float, 32)))
        {
            return FormatRead.Refused(
                $"it is {bits}-bit in format {tag}, and the engine reads 16-bit PCM (format {Pcm}) and 32-bit float (format {Float})");
        }

        return FormatRead.Ok(new WaveFormat(tag, channels, (int)rate, bits));
    }

    private static SoundRead SamplesOf(ReadOnlySpan<byte> data, WaveFormat format)
    {
        if (data.Length % format.BlockAlign != 0)
        {
            return SoundRead.Refused(
                $"its data chunk is {data.Length} bytes, not a whole number of its {format.BlockAlign}-byte frames");
        }

        var frames = data.Length / format.BlockAlign;
        var samples = new float[frames * Mixer.Channels];
        for (var frame = 0; frame < frames; frame++)
        {
            for (var channel = 0; channel < Mixer.Channels; channel++)
            {
                // A mono file gives its one channel to both of the mixer's, so it is heard in the middle
                // rather than only on the left.
                var from = (frame * format.Channels) + Math.Min(channel, format.Channels - 1);
                samples[(frame * Mixer.Channels) + channel] = format.Tag == Pcm
                    ? BinaryPrimitives.ReadInt16LittleEndian(data[(from * 2)..]) / SixteenBitFullScale
                    : BinaryPrimitives.ReadSingleLittleEndian(data[(from * 4)..]);
            }
        }

        return SoundRead.Ok(new Sound(samples, format.SampleRate));
    }

    // A chunk id or form name as its four characters, for a refusal to name, with anything unprintable left
    // out so a damaged file cannot put control characters in a log line.
    private static string Readable(ReadOnlySpan<byte> id)
    {
        Span<char> readable = stackalloc char[id.Length];
        var kept = 0;
        foreach (var character in id)
        {
            if (character is >= 0x20 and < 0x7F)
            {
                readable[kept++] = (char)character;
            }
        }

        return new string(readable[..kept]);
    }

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct WaveFormat(ushort Tag, int Channels, int SampleRate, int Bits)
    {
        public int BlockAlign => Channels * (Bits / 8);
    }

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct FormatRead(WaveFormat Format, string? Refusal)
    {
        public static FormatRead Ok(WaveFormat format) => new(format, null);

        public static FormatRead Refused(string reason) => new(default, reason);
    }
}
