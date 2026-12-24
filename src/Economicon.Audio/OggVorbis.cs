// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Audio;

/// <summary>
/// Reads an Ogg Vorbis file's frames into <see cref="Sound"/>, the engine's one compressed sound format.
/// Why Ogg Vorbis and why a decoder was adopted rather than written are in work/engine-audio/progress.md,
/// T5; the same forms the WAVE reader takes are taken here, so the two formats refuse the same files.
/// </summary>
internal static class OggVorbis
{
    /// <summary>
    /// The most sample frames a sound kept whole may hold: 8 MB of samples at the mixer's two channels,
    /// about 22 seconds at its rate. A file says how long it is in its last page, and a pack's file is
    /// untrusted input, so one claiming to be hours long would otherwise have the engine allocate them before
    /// a sample of it had been decoded (.claude/rules/moddability.md; the same rule an archive's declared
    /// sizes are held to in ZipPack). Anything longer than this is music and is read block by block
    /// (<see cref="OggVorbisBlocks"/>).
    /// </summary>
    public const int MostFramesKeptWhole = 1024 * 1024;

    /// <summary>
    /// The whole sound <paramref name="file"/> holds, or the reason the engine will not read it. For a sound
    /// a voice must start without waiting: a track too long to hold is read block by block instead
    /// (<see cref="OggVorbisBlocks"/>). The stream is closed either way.
    /// </summary>
    public static SoundRead Read(Stream file)
    {
        var open = OggVorbisBlocks.Open(file);
        if (open.Refusal is { } refusal)
        {
            return SoundRead.Refused(refusal);
        }

        using var blocks = open.Blocks!;
        if (blocks.Frames > MostFramesKeptWhole)
        {
            return SoundRead.Refused(
                $"it says it holds {blocks.Frames} sample frames, more than the {MostFramesKeptWhole} the engine keeps a sound whole for");
        }

        var samples = new float[(int)blocks.Frames * Mixer.Channels];
        var read = blocks.Read(samples);

        // The file declares its length in its last page, and a page that says more than the stream holds is
        // damage the decoder cannot see: it reads what is there and stops. Half a sound is never played.
        return read == blocks.Frames
            ? SoundRead.Ok(new Sound(samples, blocks.SampleRate))
            : SoundRead.Refused(
                $"it says it holds {blocks.Frames} sample frames and gave {read}, so it is cut short");
    }
}
