// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NVorbis;

namespace Economicon.Audio;

/// <summary>
/// One Ogg Vorbis file open for reading forwards, a block of frames at a time. The decoder holds one block
/// however long the track is, so a track of minutes costs the same memory as a short one
/// (work/engine-audio/progress.md, T5) - which is what lets a music voice read a file it never holds whole.
/// </summary>
/// <remarks>
/// Owns the stream it was opened over and closes it with itself. Not safe for two threads at once: one voice
/// reads one file.
/// </remarks>
internal sealed class OggVorbisBlocks : IDisposable
{
    /// <summary>
    /// Frames the decoder asks the file for at a time. Sized so the block is 32 KB at the mixer's two
    /// channels, which is well inside the per-core cache of every PC the engine targets and is about 90 ms
    /// of 44.1 kHz audio: short enough that a voice reading it answers quickly, long enough that a minute of
    /// music costs about 650 reads rather than tens of thousands.
    /// </summary>
    public const int BlockFrames = 4096;

    private readonly VorbisReader _reader;
    private readonly float[] _block;
    private readonly int _channels;

    private OggVorbisBlocks(VorbisReader reader)
    {
        _reader = reader;
        _channels = reader.Channels;
        _block = new float[BlockFrames * _channels];
    }

    /// <summary>The rate the file was recorded at, which a voice reads its samples over the mixer's.</summary>
    public int SampleRate => _reader.SampleRate;

    /// <summary>
    /// Sample frames the file declares in its last page. A count, not a promise: a pack's file is untrusted
    /// input, so a caller that sizes anything by this bounds it first
    /// (<see cref="OggVorbis.MostFramesKeptWhole"/>), and <see cref="Read"/> itself never trusts it at all.
    /// </summary>
    public long Frames => _reader.TotalSamples;

    /// <summary>
    /// Opens <paramref name="file"/> as Ogg Vorbis, or gives the reason the engine will not read it. A
    /// refusal closes the stream and leaves nothing open; the reason is a sentence about the file alone, for
    /// the caller that found it to put a pack and a path on.
    /// </summary>
    public static OggVorbisOpen Open(Stream file)
    {
        VorbisReader? reader;
        try
        {
            // NVorbis reports every refusal of a file it cannot read - no Ogg pages, no Vorbis stream inside
            // them, a stream cut short, bytes that do not decode - as ArgumentException, and separates them
            // only by message. A pack's file is untrusted input (.claude/rules/moddability.md), so these are
            // values here, not faults: anything else from the decoder is still a bug and still thrown.
            reader = new VorbisReader(file, closeOnDispose: true);
        }
        catch (ArgumentException refused)
        {
            file.Dispose();
            return OggVorbisOpen.Refused(ReasonFor(refused));
        }

        // More channels than the mixer has is a limit of the engine, not damage, so it is the one thing
        // checked here. A WAVE file's rate is checked because nothing in that format can catch a damaged
        // header; every Ogg page carries a checksum, so a Vorbis header the engine accepted is the rate the
        // encoder wrote, and a voice reads any rate over the mixer's (Sound.SampleRate).
        if (reader.Channels is 0 or > Mixer.Channels)
        {
            var channels = reader.Channels;
            reader.Dispose();
            return OggVorbisOpen.Refused(
                $"it has {channels.ToString(CultureInfo.InvariantCulture)} channels, and the engine reads 1 or {Mixer.Channels}");
        }

        return OggVorbisOpen.Ok(new OggVorbisBlocks(reader));
    }

    /// <summary>
    /// Fills <paramref name="frames"/> with the next interleaved frames of the file, at
    /// <see cref="Mixer.Channels"/> samples each, and gives back how many frames were written. Fewer than
    /// asked for, down to none, means the file ended. A mono file gives its one channel to both of the
    /// mixer's, exactly as the WAVE reader does, so it is heard in the middle rather than only on the left.
    /// </summary>
    public int Read(Span<float> frames)
    {
        var wanted = frames.Length / Mixer.Channels;
        var written = 0;
        while (written < wanted)
        {
            var asked = Math.Min(BlockFrames, wanted - written) * _channels;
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
    public void Dispose() => _reader.Dispose();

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
