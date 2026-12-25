// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Audio;

// The mixer's half that plays music: a voice reading a track somebody else is decoding ahead of it, rather
// than samples the engine holds whole. Its own file because Mixer.cs holds what a caller does to the mixer
// and Mixer.Sounding.cs what one held sound does to the samples. The type's summary is in Mixer.cs.
public sealed partial class Mixer
{
    /// <summary>
    /// How many music tracks one mixer plays at once. Two are heard during a cross-fade and a third may be
    /// started while one is still fading, so four leaves a game room without letting a run that cross-fades
    /// over and over hold tracks for ever (work/engine-audio/progress.md, T6).
    /// </summary>
    public const int MusicVoices = 4;

    // Said of a track whose decoder has not kept up. A constant, because it is recorded from the mixing
    // thread and building a sentence there would allocate; the refusal's own ID says which track it was.
    private const string DecoderFellBehind =
        "The track's decoder did not keep up with the mixer, so silence was played until it caught up.";

    private readonly Streaming[] _music = new Streaming[MusicVoices];

    // Said of the music voice the limit turns away, written once here for the same reason.
    private readonly string _musicLimitReached = FormattableString.Invariant(
        $"All {MusicVoices} music tracks were playing, so this one gave way to the track just asked for.");

    private int _playingMusic;
    private long _starvedFrames;
    private long _starvations;

    /// <summary>How many music tracks are playing, of the <see cref="MusicVoices"/> a mixer has.</summary>
    public int PlayingMusic => _playingMusic;

    /// <summary>
    /// How many frames of silence this mixer has played because a track's decoder had not kept up. Zero is
    /// what a run that never starved reads, whatever else it played.
    /// </summary>
    public long StarvedFrames => _starvedFrames;

    /// <summary>
    /// How many times a track ran dry, however long each lasted: a decoder that is behind for a whole second
    /// counts once, so this is the number of hitches a player would have heard.
    /// </summary>
    public long Starvations => _starvations;

    /// <summary>
    /// Starts <paramref name="track"/> playing under <paramref name="bus"/> at <paramref name="volume"/>
    /// (0 to 1) and gives back the voice it plays on. The track is already open and already being decoded,
    /// so this waits on no file, no decoder and no lock. Past <see cref="MusicVoices"/> the track that has
    /// been playing longest gives way.
    /// </summary>
    internal Voice PlayMusic(MusicTrack track, Bus bus, float volume)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentOutOfRangeException.ThrowIfNegative(volume);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(volume, FullScale);

        int slot;
        if (_playingMusic < _music.Length)
        {
            slot = _playingMusic++;
        }
        else
        {
            slot = OldestMusic();
            Refuse(SoundRefused.VoiceLimit, _music[slot].Track.Id, _musicLimitReached);
        }

        _music[slot] = new Streaming(new Voice(++_started), track, bus, volume);
        return _music[slot].Voice;
    }

    /// <summary>
    /// The voice <paramref name="track"/> is playing on, or no voice at all when it is not playing. One
    /// track plays on one voice, which is what lets a caller ask for a track by name twice over.
    /// </summary>
    internal Voice VoiceOf(MusicTrack track)
    {
        for (var slot = 0; slot < _playingMusic; slot++)
        {
            if (ReferenceEquals(_music[slot].Track, track))
            {
                return _music[slot].Voice;
            }
        }

        return default;
    }

    /// <summary>
    /// Brings a music voice that is fading out back up to its own volume, starting from the gain the fade
    /// had reached so nothing steps in the samples, over the time it had already fallen through. A voice
    /// that is not fading out is left where it is, and so is a handle whose voice has ended.
    /// </summary>
    internal void BringMusicBackUp(Voice voice)
    {
        var slot = MusicSlotOf(voice);
        if (slot >= 0)
        {
            _music[slot].BackUp();
        }
    }

    /// <summary>The track a music voice is playing, or nothing when that voice has ended.</summary>
    internal MusicTrack? TrackOf(Voice voice)
    {
        var slot = MusicSlotOf(voice);
        return slot < 0 ? null : _music[slot].Track;
    }

    // Adds every music voice to the mix and counts what their decoders did not deliver. A track that ran dry
    // adds nothing, so what the mixer plays over that stretch is the silence Render already cleared the
    // buffer to: never a block of the track over again (work/engine-audio/progress.md, T6).
    private void AddMusic(Span<float> mixed)
    {
        var voice = 0;
        while (voice < _playingMusic)
        {
            var starving = _music[voice].Starving;
            var playing = _music[voice].AddTo(mixed, Buses.GainOf(_music[voice].Bus), out var starved);
            if (starved > 0)
            {
                _starvedFrames += starved;
                if (!starving)
                {
                    // Once for the whole stretch it is behind, however many frames or renders that lasts:
                    // the frames above say how long, and this says it happened.
                    _starvations++;
                    Refuse(SoundRefused.DecoderStarved, _music[voice].Track.Id, DecoderFellBehind);
                }
            }

            if (playing)
            {
                voice++;
                continue;
            }

            // A track that ended because its file went, rather than because it was played out, says why: an
            // agent reading the mixer sees the music stop and the reason in the same place.
            if (_music[voice].Track.Fault is { } why)
            {
                Refuse(SoundRefused.Unplayable, _music[voice].Track.Id, why);
            }

            FreeMusic(voice);
        }
    }

    // A music voice that has ended gives its slot to the last one, as a sound's voice does. The track itself
    // is not closed here: whoever opened it owns it (PackMusic), and it may be played again.
    private void FreeMusic(int slot)
    {
        _music[slot] = _music[--_playingMusic];
        _music[_playingMusic] = default;
    }

    // The music voice that has been playing longest, which is the one with the lowest number.
    private int OldestMusic()
    {
        var oldest = 0;
        for (var voice = 1; voice < _playingMusic; voice++)
        {
            if (_music[voice].Voice.Number < _music[oldest].Voice.Number)
            {
                oldest = voice;
            }
        }

        return oldest;
    }

    // Where a handle's music voice is playing, or -1 when it is not playing at all.
    private int MusicSlotOf(Voice voice)
    {
        if (!voice.Exists)
        {
            return -1;
        }

        for (var slot = 0; slot < _playingMusic; slot++)
        {
            if (_music[slot].Voice == voice)
            {
                return slot;
            }
        }

        return -1;
    }

    // A music track playing: the track being decoded for it, the bus it plays under, how loud it plays, how
    // far through a fade it is and whether its decoder is behind right now.
    [StructLayout(LayoutKind.Auto)]
    private struct Streaming(Voice voice, MusicTrack track, Bus bus, float volume)
    {
        private Fade _fade;
        private bool _starving;

        public Voice Voice { get; } = voice;

        public MusicTrack Track { get; } = track;

        public Bus Bus { get; } = bus;

        public float Volume { get; set; } = volume;

        /// <summary>Whether the last mix asked this track for more frames than it had.</summary>
        public readonly bool Starving => _starving;

        public void FadeOut(int frames) => _fade.Out(frames);

        public void FadeIn(int frames) => _fade.In(frames);

        // A track a caller comes back to while it was fading out rises again from the gain it had reached.
        // One that is not fading out is already at its own volume or on its way there: nothing to bring back.
        public void BackUp()
        {
            if (_fade.FadingOut)
            {
                _fade.BackUp();
            }
        }

        // Adds what the track has ready at the gain its bus is playing at, says how many frames it could not
        // give, and answers whether any of it is still to come.
        public bool AddTo(Span<float> mixed, float busGain, out int starved)
        {
            var frames = mixed.Length / Channels;
            var at = 0;
            while (at < frames)
            {
                // Up to the end of the ring, so a mix that spans the ring's own seam asks twice.
                var ready = Track.Ready(frames - at);
                if (ready.IsEmpty)
                {
                    break;
                }

                var taken = Mix(mixed[(at * Channels)..], ready, busGain);
                Track.Taken(taken);
                at += taken;
                if (taken < ready.Length / Channels)
                {
                    // The fade ran out partway through what was ready: the frames past it are left for
                    // nothing to read, because this voice is done.
                    starved = 0;
                    _starving = false;
                    return false;
                }
            }

            starved = at < frames && !Track.Ended ? frames - at : 0;
            _starving = starved > 0;
            return !Track.Ended;
        }

        // The frames of <paramref name="ready"/> that reached the mix, which is all of them unless the fade
        // ran out first.
        private int Mix(Span<float> mixed, ReadOnlySpan<float> ready, float busGain)
        {
            var frames = ready.Length / Channels;
            for (var frame = 0; frame < frames; frame++)
            {
                if (!_fade.Stepped())
                {
                    return frame;
                }

                var gain = Volume * busGain * _fade.Gain;
                for (var channel = 0; channel < Channels; channel++)
                {
                    mixed[(frame * Channels) + channel] += gain * ready[(frame * Channels) + channel];
                }
            }

            return frames;
        }
    }
}
