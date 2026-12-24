// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Audio;

// The mixer's half that reads one voice's sound into the mix: where in the sound it has got, the rate it
// steps through it at, the seam a loop goes over, and the fade it is partway through. Its own file because
// Mixer.cs holds what a caller does to the mixer, and this holds what one voice does to the samples. The
// type's summary is in Mixer.cs.
public sealed partial class Mixer
{
    // A sound playing: the bus it plays under, where in it the mixer has got, how loud and how fast it is
    // playing, and how far through a fade it is.
    [StructLayout(LayoutKind.Auto)]
    private struct Sounding(Voice voice, Sound sound, Bus bus, float volume, float pitch, bool loops)
    {
        private readonly Sound _sound = sound;

        // How far into the sound the next output frame reads, in the sound's own frames and fractions of
        // one. A sound recorded at another rate, or played at another pitch, advances by a fraction, and
        // the frame read is interpolated between the two frames it falls between.
        private double _read;

        private int _fadeFrames;
        private int _fadeLeft;

        public Voice Voice { get; } = voice;

        public Bus Bus { get; } = bus;

        // Which sound of the content is playing, for Mixer.PlayingAt to report.
        public NamespacedId Sound { get; } = sound.Id;

        public bool Loops { get; } = loops;

        public float Volume { get; set; } = volume;

        public float Pitch { get; set; } = pitch;

        public void FadeOver(int frames)
        {
            _fadeFrames = frames;
            _fadeLeft = frames;
        }

        // Adds what the sound reaches of the mix at the gain its bus is playing at, and answers whether any
        // of it is still to come. A voice whose bus is muted is mixed at nothing and plays on all the same,
        // so it is heard again from where it got to rather than from its start.
        public bool AddTo(Span<float> mixed, float busGain)
        {
            var samples = _sound.Samples.Span;
            var frames = _sound.Frames;
            if (frames == 0)
            {
                return false;
            }

            var step = _sound.SampleRate / (double)SampleRate * Pitch;
            var outputFrames = mixed.Length / Channels;

            for (var frame = 0; frame < outputFrames; frame++)
            {
                if (FadedOut())
                {
                    return false;
                }

                var gain = Volume * busGain * FadeGain();
                var at = (int)_read;
                var fraction = (float)(_read - at);
                var next = at + 1 < frames ? at + 1 : (Loops ? 0 : at);

                for (var channel = 0; channel < Channels; channel++)
                {
                    var from = samples[(at * Channels) + channel];
                    var to = samples[(next * Channels) + channel];
                    mixed[(frame * Channels) + channel] += gain * (from + ((to - from) * fraction));
                }

                _read += step;
                if (_read >= frames)
                {
                    if (!Loops)
                    {
                        return false;
                    }

                    // A loop carries the fraction it overran by into the next pass, so the seam is one step
                    // like every other and the waveform goes on without a gap.
                    _read %= frames;
                }
            }

            return true;
        }

        // Steps a fade on by one frame, and answers whether it has run out. The fade's last frame is
        // silent, so a voice that fades out never ends on a step down from whatever it was still sounding
        // at; the frame after that is where it ends.
        private bool FadedOut()
        {
            if (_fadeFrames == 0)
            {
                return false;
            }

            if (_fadeLeft == 0)
            {
                return true;
            }

            _fadeLeft--;
            return false;
        }

        // The quarter cosine the fade follows: full at the start, nothing at the end, and equal power with
        // the fade-in that will pair with it (work/engine-audio/progress.md, T2). One outside a fade.
        private readonly float FadeGain() =>
            _fadeFrames == 0 ? 1f : MathF.Sin(MathF.PI / 2f * _fadeLeft / _fadeFrames);
    }
}
