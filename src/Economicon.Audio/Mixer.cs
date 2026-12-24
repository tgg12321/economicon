// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Audio;

/// <summary>
/// Sums the sounds playing into samples a caller asks for, on the caller's own thread and with no audio
/// device involved: an open device is one more caller, and a test is another
/// (work/engine-audio/progress.md, T1).
/// </summary>
public sealed class Mixer
{
    /// <summary>Sample frames the mixer works in per second.</summary>
    /// <remarks>
    /// 48 kHz, the rate desktop systems mix at; a device that wants another rate gets the conversion from
    /// the platform, not from here (work/engine-audio/progress.md, T1).
    /// </remarks>
    public const int SampleRate = 48_000;

    /// <summary>Channels in a sample frame: left then right, as every sound and mix here is interleaved.</summary>
    public const int Channels = 2;

    // Samples run from -1 to 1 (32-bit float, as SDL_AUDIO_F32 takes them), so a sum of several sounds is
    // held at 1 rather than being allowed past it, where a device would wrap it into a crack of noise.
    private const float FullScale = 1f;

    private readonly Voice[] _voices;

    private int _playing;

    /// <summary>A mixer that plays at most <paramref name="voiceLimit"/> sounds at once.</summary>
    public Mixer(int voiceLimit)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(voiceLimit, 1);

        _voices = new Voice[voiceLimit];
    }

    /// <summary>How many sounds are playing.</summary>
    public int Playing => _playing;

    /// <summary>
    /// Starts <paramref name="samples"/> playing, interleaved at <see cref="SampleRate"/> and
    /// <see cref="Channels"/>. False when every voice is taken and the sound is not played at all.
    /// </summary>
    public bool Play(ReadOnlyMemory<float> samples)
    {
        if (_playing == _voices.Length)
        {
            return false;
        }

        _voices[_playing++] = new Voice(samples);
        return true;
    }

    /// <summary>
    /// Writes the next <paramref name="mixed"/>.Length samples of everything playing into
    /// <paramref name="mixed"/>, whatever was in it before. A sound that runs out during these samples plays
    /// to its end and leaves its voice.
    /// </summary>
    public void Render(Span<float> mixed)
    {
        mixed.Clear();

        var voice = 0;
        while (voice < _playing)
        {
            if (_voices[voice].AddTo(mixed))
            {
                voice++;
            }
            else
            {
                // A voice that has played out gives its slot to the last one, so the voices in play stay at
                // the front of the array and nothing is moved but the one slot.
                _voices[voice] = _voices[--_playing];
                _voices[_playing] = default;
            }
        }

        for (var sample = 0; sample < mixed.Length; sample++)
        {
            mixed[sample] = Math.Clamp(mixed[sample], -FullScale, FullScale);
        }
    }

    // A sound playing: its samples and how far through them the mixer has got.
    private struct Voice(ReadOnlyMemory<float> samples)
    {
        private readonly ReadOnlyMemory<float> _samples = samples;

        private int _played;

        // Adds what is left of the sound to as much of the mix as it reaches, and answers whether any of the
        // sound is still to come.
        public bool AddTo(Span<float> mixed)
        {
            var left = _samples.Span[_played..];
            var reached = Math.Min(left.Length, mixed.Length);

            for (var sample = 0; sample < reached; sample++)
            {
                mixed[sample] += left[sample];
            }

            _played += reached;
            return _played < _samples.Length;
        }
    }
}
