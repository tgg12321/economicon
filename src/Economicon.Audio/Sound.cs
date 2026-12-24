// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Audio;

/// <summary>
/// One sound's samples, interleaved over <see cref="Mixer.Channels"/> at the rate its own file was recorded
/// at. The rate travels with the samples because a voice reads them at that rate over the mixer's own
/// (work/engine-audio/progress.md, T2), so a file need not be recorded at the mixer's rate to be played.
/// </summary>
public readonly record struct Sound(ReadOnlyMemory<float> Samples, int SampleRate)
{
    /// <summary>Sample frames the sound holds, each of <see cref="Mixer.Channels"/> samples.</summary>
    public int Frames => Samples.Length / Mixer.Channels;
}
