// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;

namespace Economicon.Audio;

/// <summary>
/// One RIFF WAVE file open for reading forwards, a block of frames at a time. The reader holds one block
/// however long the file is, so a track of minutes costs the same memory as a short sound, exactly as the
/// compressed reader does (work/engine-audio/progress.md, T6).
/// </summary>
/// <inheritdoc cref="ISoundBlocks" path="/remarks"/>
internal sealed class WavBlocks : ISoundBlocks
{
    private readonly Stream _file;
    private readonly WaveFormat _format;
    private readonly long _dataAt;
    private readonly byte[] _block;

    private long _frame;

    private WavBlocks(Stream file, WaveFormat format, long dataAt, long frames)
    {
        _file = file;
        _format = format;
        _dataAt = dataAt;
        Frames = frames;
        _block = new byte[ISoundBlocks.BlockFrames * format.BlockAlign];
    }

    /// <inheritdoc/>
    public int SampleRate => _format.SampleRate;

    /// <inheritdoc/>
    public long Frames { get; }

    /// <summary>
    /// Opens <paramref name="file"/> as RIFF WAVE, or gives the reason the engine will not read it. A
    /// refusal closes the stream and leaves nothing open; the reason is a sentence about the file alone, for
    /// the caller that found it to put a pack and a path on.
    /// </summary>
    public static SoundOpen Open(Stream file)
    {
        ArgumentNullException.ThrowIfNull(file);

        var walked = Walk(file, out var format, out var dataAt, out var dataBytes);
        if (walked is not null)
        {
            file.Dispose();
            return SoundOpen.Refused(walked);
        }

        file.Position = dataAt;
        return SoundOpen.Ok(new WavBlocks(file, format, dataAt, dataBytes / format.BlockAlign));
    }

    /// <inheritdoc/>
    public int Read(Span<float> frames)
    {
        var wanted = (int)Math.Min(frames.Length / Mixer.Channels, Frames - _frame);
        var written = 0;
        while (written < wanted)
        {
            var asked = Math.Min(ISoundBlocks.BlockFrames, wanted - written) * _format.BlockAlign;
            var got = _file.ReadAtLeast(_block.AsSpan(0, asked), asked, throwOnEndOfStream: false);
            var read = got / _format.BlockAlign;
            if (read == 0)
            {
                break;
            }

            _format.Spread(_block.AsSpan(0, read * _format.BlockAlign), frames[(written * Mixer.Channels)..]);
            written += read;
            _frame += read;
        }

        return written;
    }

    /// <inheritdoc/>
    public void Restart()
    {
        _file.Position = _dataAt;
        _frame = 0;
    }

    /// <inheritdoc/>
    public void Dispose() => _file.Dispose();

    // Walks the file's chunks to its data, or gives the reason the engine will not read it. A chunk the
    // engine has no use for is stepped over, which is how a file that carries its author's name or a cue
    // list between its format and its samples still plays.
    private static string? Walk(Stream file, out WaveFormat format, out long dataAt, out long dataBytes)
    {
        format = default;
        dataAt = 0;
        dataBytes = 0;
        if (TheRiffHeader(file) is { } wrongHeader)
        {
            return wrongHeader;
        }

        var read = false;
        Span<byte> chunk = stackalloc byte[8];
        while (file.ReadAtLeast(chunk, chunk.Length, throwOnEndOfStream: false) == chunk.Length)
        {
            var id = chunk[..4];
            var length = BinaryPrimitives.ReadInt32LittleEndian(chunk[4..]);
            if (length < 0 || file.Position + length > file.Length)
            {
                return $"its '{Readable(id)}' chunk says it is {length} bytes, which the file does not hold";
            }

            if (id.SequenceEqual("fmt "u8))
            {
                if (TheFormat(file, length, out format) is { } wrongFormat)
                {
                    return wrongFormat;
                }

                read = true;
            }
            else if (id.SequenceEqual("data"u8))
            {
                if (!read)
                {
                    return "its data chunk comes before its fmt chunk";
                }

                dataAt = file.Position;
                dataBytes = length;
                return length % format.BlockAlign == 0
                    ? null
                    : $"its data chunk is {length} bytes, not a whole number of its {format.BlockAlign}-byte frames";
            }

            // A chunk's data is padded to an even length, so the next chunk starts on a word boundary.
            file.Position += length + (length % 2);
        }

        return "it holds no data chunk";
    }

    // The 12 bytes every RIFF WAVE file begins with, or the reason this one is not a WAVE file at all.
    private static string? TheRiffHeader(Stream file)
    {
        Span<byte> header = stackalloc byte[12];
        if (file.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) < header.Length
            || !header[..4].SequenceEqual("RIFF"u8))
        {
            return "it does not begin with a RIFF header";
        }

        return header[8..12].SequenceEqual("WAVE"u8)
            ? null
            : $"its RIFF form is '{Readable(header[8..12])}', not WAVE";
    }

    // The fmt chunk, read into a buffer of the longest form the engine reads: anything the chunk carries past
    // that is an extension no format here uses, and is stepped over with the rest of the chunk.
    private static string? TheFormat(Stream file, int length, out WaveFormat format)
    {
        Span<byte> chunk = stackalloc byte[WaveFormat.MostBytes];
        var wanted = Math.Min(length, chunk.Length);
        var read = file.ReadAtLeast(chunk[..wanted], wanted, throwOnEndOfStream: false);
        file.Position -= read;
        return WaveFormat.ReasonItIsNotAFormatTheEngineReads(chunk[..read], out format);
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
}
