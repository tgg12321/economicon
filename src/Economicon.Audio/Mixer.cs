// SPDX-License-Identifier: AGPL-3.0-only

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
public sealed partial class Mixer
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
        _voiceLimitReached = FormattableString.Invariant(
            $"All {voiceLimit} voices were playing, so this one gave way to the sound just asked for.");
    }

    /// <summary>How many voices are playing, music and sound effects together.</summary>
    public int Playing => _playing + _playingMusic;

    /// <summary>How many sounds this mixer plays at once before one has to give way.</summary>
    public int VoiceLimit => _voices.Length;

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

        int slot;
        if (_playing < _voices.Length)
        {
            slot = _playing++;
        }
        else
        {
            slot = Oldest();
            Refuse(SoundRefused.VoiceLimit, _voices[slot].Sound, _voiceLimitReached);
        }

        _voices[slot] = new Sounding(new Voice(++_started), sound, bus, volume, pitch, loops);
        return _voices[slot].Voice;
    }

    /// <summary>Whether <paramref name="voice"/> is still playing.</summary>
    public bool IsPlaying(Voice voice) => SlotOf(voice) >= 0 || MusicSlotOf(voice) >= 0;

    /// <summary>
    /// The <paramref name="at"/>th voice in play, from 0 to <see cref="Playing"/> less one: the sound
    /// effects first and the music after them. The order is the mixer's own and changes as voices end, so it
    /// is read for what is playing right now and never kept.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">No voice is playing in that place.</exception>
    public PlayingSound PlayingAt(int at)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(at);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(at, Playing);

        if (at >= _playing)
        {
            ref var music = ref _music[at - _playing];
            return new PlayingSound(
                music.Voice, music.Track.Id, music.Bus, music.Volume, Pitch: 1f, music.Track.Loops)
            {
                Streams = true,
                Starving = music.Starving,
                Ahead = music.Track.Ahead,
            };
        }

        ref var voice = ref _voices[at];
        return new PlayingSound(
            voice.Voice, voice.Sound, voice.Bus, voice.Volume, voice.Pitch, voice.Loops);
    }

    /// <summary>
    /// The bus <paramref name="voice"/> plays under, or no bus at all when it has already ended.
    /// </summary>
    public Bus BusOf(Voice voice)
    {
        var slot = SlotOf(voice);
        if (slot >= 0)
        {
            return _voices[slot].Bus;
        }

        var music = MusicSlotOf(voice);
        return music < 0 ? default : _music[music].Bus;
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
        if (slot >= 0)
        {
            _voices[slot].Volume = volume;
            return true;
        }

        var music = MusicSlotOf(voice);
        if (music < 0)
        {
            return false;
        }

        _music[music].Volume = volume;
        return true;
    }

    /// <summary>
    /// Plays <paramref name="voice"/> at <paramref name="pitch"/> (<see cref="SlowestPitch"/> to
    /// <see cref="FastestPitch"/>) from the next samples rendered on, carrying on from where it has got to.
    /// False when the voice has already ended, and false for a music track: a track plays at the rate it was
    /// recorded at, and nothing in the engine pitches one.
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
        if (slot >= 0)
        {
            Free(slot);
            return true;
        }

        var music = MusicSlotOf(voice);
        if (music < 0)
        {
            return false;
        }

        FreeMusic(music);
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
        if (slot >= 0)
        {
            _voices[slot].FadeOut(frames);
            return true;
        }

        var music = MusicSlotOf(voice);
        if (music < 0)
        {
            return false;
        }

        _music[music].FadeOut(frames);
        return true;
    }

    /// <summary>
    /// Brings <paramref name="voice"/> up from silence to its own volume over <paramref name="seconds"/>,
    /// following the quarter cosine progress.md records, which holds the power steady against a fade out of
    /// the same length started with it: that is a cross-fade. A fade of no time leaves the voice playing at
    /// its own volume. False when the voice has already ended.
    /// </summary>
    public bool FadeIn(Voice voice, float seconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seconds);

        // Rounded, not truncated: a fade of all but a hair of a frame is that frame, never none of it.
        var frames = (int)MathF.Round(seconds * SampleRate);
        var slot = SlotOf(voice);
        if (slot >= 0)
        {
            _voices[slot].FadeIn(frames);
            return true;
        }

        var music = MusicSlotOf(voice);
        if (music < 0)
        {
            return false;
        }

        _music[music].FadeIn(frames);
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

        AddMusic(mixed);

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
}
