// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Audio;

/// <summary>
/// One sound's samples, interleaved over <see cref="Mixer.Channels"/> at the rate its own file was recorded
/// at. The rate travels with the samples because a voice reads them at that rate over the mixer's own
/// (work/engine-audio/progress.md, T2), so a file need not be recorded at the mixer's rate to be played.
/// </summary>
public readonly record struct Sound(ReadOnlyMemory<float> Samples, int SampleRate)
{
    /// <summary>
    /// Which sound of the content these samples are, so a voice playing them can say what it is playing
    /// (<see cref="PlayingSound"/>). No ID at all for samples read straight out of a file, which is what a
    /// test and the WAVE reader hand over: a sound becomes one of the content when a def names it.
    /// </summary>
    public NamespacedId Id { get; init; }

    /// <summary>Sample frames the sound holds, each of <see cref="Mixer.Channels"/> samples.</summary>
    public int Frames => Samples.Length / Mixer.Channels;
}
