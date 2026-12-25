// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Audio;

/// <summary>
/// One sound file open for reading forwards, a block of frames at a time, in the mixer's channel layout.
/// Both formats the engine reads answer this, so a music track plays the same way whichever of them it is
/// (work/engine-audio/progress.md, T6).
/// </summary>
/// <remarks>
/// Owns the stream it was opened over and closes it with itself. Not safe for two threads at once: one
/// track reads one file, on whichever thread decodes it.
/// </remarks>
internal interface ISoundBlocks : IDisposable
{
    /// <summary>
    /// Frames a reader asks the file for at a time. Sized so the block is 32 KB at the mixer's two channels,
    /// which is well inside the per-core cache of every PC the engine targets and is about 90 ms of 44.1 kHz
    /// audio: short enough that a voice reading it answers quickly, long enough that a minute of music costs
    /// about 650 reads rather than tens of thousands (work/engine-audio/progress.md, T5).
    /// </summary>
    public const int BlockFrames = 4096;

    /// <summary>
    /// The most sample frames a sound kept whole may hold: 8 MB of samples at the mixer's two channels,
    /// about 22 seconds at its rate. A file says how long it is in its header, and a pack's file is untrusted
    /// input, so one claiming to be hours long would otherwise have the engine allocate them before a sample
    /// of it had been read (.claude/rules/moddability.md; the same rule an archive's declared sizes are held
    /// to in ZipPack). Anything longer than this is music and is read block by block.
    /// </summary>
    public const int MostFramesKeptWhole = 1024 * 1024;

    /// <summary>The rate the file was recorded at, which a voice reads its samples over the mixer's.</summary>
    public int SampleRate { get; }

    /// <summary>
    /// Sample frames the file says it holds. A count, not a promise: a pack's file is untrusted input, so a
    /// caller that sizes anything by this bounds it first (<see cref="MostFramesKeptWhole"/>), and the frames
    /// <see cref="Read"/> gives are the frames that were really there.
    /// </summary>
    public long Frames { get; }

    /// <summary>
    /// Fills <paramref name="frames"/> with the next interleaved frames of the file, at
    /// <see cref="Mixer.Channels"/> samples each, and gives back how many frames were written. Fewer than
    /// asked for, down to none, means the file ended. A mono file gives its one channel to both of the
    /// mixer's, so it is heard in the middle rather than only on the left.
    /// </summary>
    public int Read(Span<float> frames);

    /// <summary>
    /// Goes back to the file's first frame, so the next <see cref="Read"/> starts the sound again. This is
    /// how a track loops: the seam is inside the reader, and what comes out of it carries straight on.
    /// </summary>
    public void Restart();
}
