// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Audio;

/// <summary>
/// Reads a RIFF WAVE file's frames into <see cref="Sound"/>, the uncompressed sound format the engine reads.
/// The forms it reads, and why the boundary falls there, are in work/engine-audio/progress.md, T2; the file
/// itself is walked by <see cref="WavBlocks"/>, so a sound kept whole and a track read block by block make
/// sense of exactly the same files.
/// </summary>
internal static class Wav
{
    /// <summary>
    /// The whole sound <paramref name="file"/> holds, or the reason the engine will not read it. For a sound
    /// a voice must start without waiting: a track too long to hold is read block by block instead
    /// (<see cref="WavBlocks"/>). The stream is closed either way.
    /// </summary>
    public static SoundRead Read(Stream file)
    {
        var open = WavBlocks.Open(file);
        if (open.Refusal is { } refusal)
        {
            return SoundRead.Refused(refusal);
        }

        using var blocks = open.Blocks!;
        if (blocks.Frames > ISoundBlocks.MostFramesKeptWhole)
        {
            return SoundRead.Refused(
                $"it holds {blocks.Frames} sample frames, more than the {ISoundBlocks.MostFramesKeptWhole} the engine keeps a sound whole for");
        }

        var samples = new float[(int)blocks.Frames * Mixer.Channels];
        var read = blocks.Read(samples);

        // The data chunk's length is what the file said it holds, and bytes that are not there are damage the
        // walk cannot see: it reads what is there and stops. Half a sound is never played.
        return read == blocks.Frames
            ? SoundRead.Ok(new Sound(samples, blocks.SampleRate))
            : SoundRead.Refused(
                $"its data chunk says it holds {blocks.Frames} sample frames and gave {read}, so it is cut short");
    }
}
