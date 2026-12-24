// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Audio;

/// <summary>
/// Sums the sounds playing into samples a caller asks for, on the caller's own thread and with no audio
/// device involved: an open device is one more caller, and a test is another
/// (work/engine-audio/progress.md, T1).
/// </summary>
/// <remarks>
/// One mixer belongs to one thread. Starting, changing and stopping voices and rendering them all touch the
/// same voices without a lock; T7, which gives the device a thread of its own, is where the handover between
/// the frame thread and the device's belongs.
/// </remarks>
public sealed class Mixer
{
    /// <summary>Sample frames the mixer works in per second.</summary>
    /// <remarks>
    /// 48 kHz, the rate desktop systems mix at; a device that wants another rate gets the conversion from
    /// the platform, not from here (work/engine-audio/progress.md, T1). A sound recorded at another rate is
    /// played by reading it faster or slower, so its own rate costs it nothing but that.
    /// </remarks>
    public const int SampleRate = 48_000;

    /// <summary>Channels in a sample frame: left then right, as every sound and mix here is interleaved.</summary>
    public const int Channels = 2;

    /// <summary>The slowest a voice may be pitched: two octaves below the sound's own pitch.</summary>
    public const float SlowestPitch = 0.25f;

    /// <summary>The fastest a voice may be pitched: two octaves above the sound's own pitch.</summary>
    public const float FastestPitch = 4f;

    // Samples run from -1 to 1 (32-bit float, as SDL_AUDIO_F32 takes them), so a sum of several sounds is
    // held at 1 rather than being allowed past it, where a device would wrap it into a crack of noise.
    private const float FullScale = 1f;

    private readonly Sounding[] _voices;

    private int _playing;

    // Voices started over this mixer's whole life, so the next one's number is one more and no number is
    // ever given out twice. It also orders the voices by age, which is how one is chosen to give way.
    private long _started;

    /// <summary>A mixer that plays at most <paramref name="voiceLimit"/> sounds at once.</summary>
    public Mixer(int voiceLimit)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(voiceLimit, 1);

        _voices = new Sounding[voiceLimit];
    }

    /// <summary>How many sounds are playing.</summary>
    public int Playing => _playing;

    /// <summary>
    /// The volume buses these voices play under, which a content load fills and a game sets a volume or a
    /// mute on while sound is playing (work/engine-audio/progress.md, T3). One mixer holds one tree.
    /// </summary>
    public Buses Buses { get; } = new();

    /// <summary>
    /// Starts <paramref name="sound"/> playing under <paramref name="bus"/> at <paramref name="volume"/>
    /// (0 to 1) and <paramref name="pitch"/> (<see cref="SlowestPitch"/> to <see cref="FastestPitch"/>),
    /// repeating while <paramref name="loops"/>, and gives back the voice it plays on. Past the voice limit
    /// the voice that has been playing longest gives way, so a sound asked for is always heard
    /// (work/engine-audio/progress.md, T2).
    /// </summary>
    public Voice Play(Sound sound, Bus bus, float volume, float pitch, bool loops)
    {
        // A rate of nothing would leave the voice reading its first frame for ever, which is a silent hang
        // rather than a sound: a sound without a rate is no sound at all.
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sound.SampleRate, nameof(sound));
        ArgumentOutOfRangeException.ThrowIfNegative(volume);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(volume, FullScale);
        ArgumentOutOfRangeException.ThrowIfLessThan(pitch, SlowestPitch);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pitch, FastestPitch);

        var slot = _playing < _voices.Length ? _playing++ : Oldest();
        _voices[slot] = new Sounding(new Voice(++_started), sound, bus, volume, pitch, loops);
        return _voices[slot].Voice;
    }

    /// <summary>Whether <paramref name="voice"/> is still playing.</summary>
    public bool IsPlaying(Voice voice) => SlotOf(voice) >= 0;

    /// <summary>
    /// The bus <paramref name="voice"/> plays under, or no bus at all when it has already ended.
    /// </summary>
    public Bus BusOf(Voice voice)
    {
        var slot = SlotOf(voice);
        return slot < 0 ? default : _voices[slot].Bus;
    }

    /// <summary>
    /// Plays <paramref name="voice"/> at <paramref name="volume"/> (0 to 1) from the next samples rendered
    /// on. False when the voice has already ended.
    /// </summary>
    public bool SetVolume(Voice voice, float volume)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(volume);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(volume, FullScale);

        var slot = SlotOf(voice);
        if (slot < 0)
        {
            return false;
        }

        _voices[slot].Volume = volume;
        return true;
    }

    /// <summary>
    /// Plays <paramref name="voice"/> at <paramref name="pitch"/> (<see cref="SlowestPitch"/> to
    /// <see cref="FastestPitch"/>) from the next samples rendered on, carrying on from where it has got to.
    /// False when the voice has already ended.
    /// </summary>
    public bool SetPitch(Voice voice, float pitch)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pitch, SlowestPitch);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pitch, FastestPitch);

        var slot = SlotOf(voice);
        if (slot < 0)
        {
            return false;
        }

        _voices[slot].Pitch = pitch;
        return true;
    }

    /// <summary>
    /// Ends <paramref name="voice"/> at once: nothing of it reaches the next samples rendered. False when
    /// the voice had already ended.
    /// </summary>
    public bool Stop(Voice voice)
    {
        var slot = SlotOf(voice);
        if (slot < 0)
        {
            return false;
        }

        Free(slot);
        return true;
    }

    /// <summary>
    /// Ends <paramref name="voice"/> over <paramref name="seconds"/>, its volume following the quarter
    /// cosine progress.md records, and takes its voice when the fade is done. A fade of no time is
    /// <see cref="Stop"/>. False when the voice has already ended.
    /// </summary>
    public bool FadeOut(Voice voice, float seconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seconds);

        // Rounded, not truncated: a fade of all but a hair of a frame is that frame, never none of it.
        var frames = (int)MathF.Round(seconds * SampleRate);
        if (frames == 0)
        {
            return Stop(voice);
        }

        var slot = SlotOf(voice);
        if (slot < 0)
        {
            return false;
        }

        _voices[slot].FadeOver(frames);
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
            if (_voices[voice].AddTo(mixed, Buses.GainOf(_voices[voice].Bus)))
            {
                voice++;
            }
            else
            {
                Free(voice);
            }
        }

        for (var sample = 0; sample < mixed.Length; sample++)
        {
            mixed[sample] = Math.Clamp(mixed[sample], -FullScale, FullScale);
        }
    }

    // A voice that has ended gives its slot to the last one, so the voices in play stay at the front of the
    // array and nothing is moved but the one slot. It leaves the slots unordered, which is why the oldest
    // voice is found by its number rather than by its place.
    private void Free(int slot)
    {
        _voices[slot] = _voices[--_playing];
        _voices[_playing] = default;
    }

    // The voice that has been playing longest, which is the one with the lowest number.
    private int Oldest()
    {
        var oldest = 0;
        for (var voice = 1; voice < _playing; voice++)
        {
            if (_voices[voice].Voice.Number < _voices[oldest].Voice.Number)
            {
                oldest = voice;
            }
        }

        return oldest;
    }

    // Where a handle's voice is playing, or -1 when it is not playing at all. A linear walk over the voices
    // in play, which is at most the voice limit and allocates nothing.
    private int SlotOf(Voice voice)
    {
        if (!voice.Exists)
        {
            return -1;
        }

        for (var slot = 0; slot < _playing; slot++)
        {
            if (_voices[slot].Voice == voice)
            {
                return slot;
            }
        }

        return -1;
    }

    // A sound playing: the bus it plays under, where in it the mixer has got, how loud and how fast it is
    // playing, and how far through a fade it is.
    [StructLayout(LayoutKind.Auto)]
    private struct Sounding(Voice voice, Sound sound, Bus bus, float volume, float pitch, bool loops)
    {
        private readonly Sound _sound = sound;
        private readonly bool _loops = loops;

        // How far into the sound the next output frame reads, in the sound's own frames and fractions of
        // one. A sound recorded at another rate, or played at another pitch, advances by a fraction, and
        // the frame read is interpolated between the two frames it falls between.
        private double _read;

        private int _fadeFrames;
        private int _fadeLeft;

        public Voice Voice { get; } = voice;

        public Bus Bus { get; } = bus;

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
                var next = at + 1 < frames ? at + 1 : (_loops ? 0 : at);

                for (var channel = 0; channel < Channels; channel++)
                {
                    var from = samples[(at * Channels) + channel];
                    var to = samples[(next * Channels) + channel];
                    mixed[(frame * Channels) + channel] += gain * (from + ((to - from) * fraction));
                }

                _read += step;
                if (_read >= frames)
                {
                    if (!_loops)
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
