// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NVorbis;

namespace Economicon.Audio;

/// <summary>
/// One Ogg Vorbis file open for reading forwards, a block of frames at a time. The decoder holds one block
/// however long the track is, so a track of minutes costs the same memory as a short one
/// (work/engine-audio/progress.md, T5) - which is what lets a music voice read a file it never holds whole.
/// </summary>
/// <inheritdoc cref="ISoundBlocks" path="/remarks"/>
internal sealed class OggVorbisBlocks : ISoundBlocks
{
    private readonly Stream _file;
    private readonly float[] _block;
    private readonly int _channels;

    private VorbisReader _reader;

    private OggVorbisBlocks(Stream file, VorbisReader reader)
    {
        _file = file;
        _reader = reader;
        _channels = reader.Channels;
        _block = new float[ISoundBlocks.BlockFrames * _channels];
    }

    /// <inheritdoc/>
    public int SampleRate => _reader.SampleRate;

    /// <inheritdoc/>
    public long Frames => _reader.TotalSamples;

    /// <summary>
    /// Opens <paramref name="file"/> as Ogg Vorbis, or gives the reason the engine will not read it. A
    /// refusal closes the stream and leaves nothing open; the reason is a sentence about the file alone, for
    /// the caller that found it to put a pack and a path on.
    /// </summary>
    public static SoundOpen Open(Stream file)
    {
        VorbisReader? reader;
        try
        {
            // NVorbis reports every refusal of a file it cannot read - no Ogg pages, no Vorbis stream inside
            // them, a stream cut short, bytes that do not decode - as ArgumentException, and separates them
            // only by message. A pack's file is untrusted input (.claude/rules/moddability.md), so these are
            // values here, not faults: anything else from the decoder is still a bug and still thrown.
            reader = new VorbisReader(file, closeOnDispose: false);
        }
        catch (ArgumentException refused)
        {
            file.Dispose();
            return SoundOpen.Refused(ReasonFor(refused));
        }

        // More channels than the mixer has is a limit of the engine, not damage, so it is the one thing
        // checked here. A WAVE file's rate is checked because nothing in that format can catch a damaged
        // header; every Ogg page carries a checksum, so a Vorbis header the engine accepted is the rate the
        // encoder wrote, and a voice reads any rate over the mixer's (Sound.SampleRate).
        if (reader.Channels is 0 or > Mixer.Channels)
        {
            var channels = reader.Channels;
            reader.Dispose();
            file.Dispose();
            return SoundOpen.Refused(
                $"it has {channels.ToString(CultureInfo.InvariantCulture)} channels, and the engine reads 1 or {Mixer.Channels}");
        }

        return SoundOpen.Ok(new OggVorbisBlocks(file, reader));
    }

    /// <inheritdoc/>
    public int Read(Span<float> frames)
    {
        var wanted = frames.Length / Mixer.Channels;
        var written = 0;
        while (written < wanted)
        {
            var asked = Math.Min(ISoundBlocks.BlockFrames, wanted - written) * _channels;
            var read = _reader.ReadSamples(_block, 0, asked) / _channels;
            if (read == 0)
            {
                break;
            }

            Spread(_block.AsSpan(0, read * _channels), frames[(written * Mixer.Channels)..], _channels);
            written += read;
        }

        return written;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// By decoding the file again from its first byte rather than by seeking, because NVorbis 0.10.5's seek
    /// to the start gives samples that are not the ones a fresh read gives: the first block comes back
    /// without the block it laps with, which at the seam of a loop is the click this method exists to avoid
    /// (measured, work/engine-audio/progress.md, T6). Reading the header again costs one page and happens
    /// once a pass on whichever thread decodes, never on the frame thread.
    /// </remarks>
    public void Restart()
    {
        _reader.Dispose();
        _file.Position = 0;
        _reader = new VorbisReader(_file, closeOnDispose: false);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _reader.Dispose();
        _file.Dispose();
    }

    // The file's frames in the mixer's channel layout. Stereo is a copy; mono is one sample to both.
    private static void Spread(ReadOnlySpan<float> read, Span<float> frames, int channels)
    {
        if (channels == Mixer.Channels)
        {
            read.CopyTo(frames);
            return;
        }

        for (var frame = 0; frame < read.Length; frame++)
        {
            frames.Slice(frame * Mixer.Channels, Mixer.Channels).Fill(read[frame]);
        }
    }

    // Which refusal the decoder gave, as a sentence about the file. The two messages it separates its
    // refusals by are the only thing it offers: a file with no Ogg pages at all reads differently to a
    // reader than one whose pages are there but whose audio does not decode.
    private static string ReasonFor(ArgumentException refused) =>
        refused.Message.Contains("container", StringComparison.Ordinal)
            ? "it holds no Ogg stream"
            : "its Ogg stream holds no Vorbis audio that can be decoded, so it is cut short or damaged";
}
