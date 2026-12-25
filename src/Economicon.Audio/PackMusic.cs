// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Audio;

/// <summary>
/// The music tracks a content load's packs hold, each playable by ID through one mixer. A track's file is
/// found exactly as a sound's is (<see cref="PackSounds"/>), so a mod replaces a base pack's music by
/// shipping a file at the same path; what differs is that the file is held open and read as it plays rather
/// than decoded whole (goal.md, *Music streams*).
/// </summary>
/// <remarks>
/// Register <see cref="MusicDef"/> in the module and run <see cref="Load"/> after
/// <see cref="PackSounds.Load"/>, which builds the bus tree a track's bus is looked up in.
/// <see cref="Load"/> opens every track and starts decoding it ahead, so <see cref="Play"/> waits on no
/// file, no decoder and no lock. Dispose this before the packs its files came from.
/// </remarks>
public sealed class PackMusic(ContentLookup lookup, Mixer mixer) : IDisposable
{
    // Said of a play of an ID the content has no track for. A constant, because a play happens on the frame
    // thread and building a sentence there would allocate; the ID the refusal carries says which track.
    private const string NoPackHoldsIt =
        "No pack of this load holds a music track of that ID, so nothing was played.";

    private readonly Dictionary<NamespacedId, Open> _tracks = [];

    /// <summary>Register <see cref="MusicDef"/> under this ID with the host's generated JSON metadata.</summary>
    public static NamespacedId DefType => new("engine:music");

    /// <summary>How many tracks of this load are open and being decoded ahead.</summary>
    public int Tracks => _tracks.Count;

    /// <summary>
    /// Validates the merged music defs on the loading thread and opens each one's file out of the packs,
    /// reporting the pack, the file and what was wrong with anything it cannot play. A fault leaves that
    /// track unplayable, and the mixer remembers it as a refusal for an agent to read; the rest still load.
    /// Whatever an earlier load opened is stopped and closed first.
    /// </summary>
    public void Load(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(faults);

        Close();

        // The bus tree is PackSounds.Load's to build and it runs first. A load whose bus defs are themselves
        // wrong leaves no tree, and every track here would then be reported as naming a bus no pack holds,
        // for a mistake the bus defs made. A load that simply holds no bus def is not that: there each track
        // names a bus no pack holds and is reported for it, as a sound is (progress.md, T13).
        if (mixer.Buses.TheTreeFaulted)
        {
            return;
        }

        foreach (var def in defs)
        {
            if (def.Value is MusicDef music)
            {
                Read(def, music, faults);
            }
        }
    }

    /// <summary>
    /// Plays the track <paramref name="id"/> names, at the volume and looping its def asked for, and gives
    /// back the voice. A track that is already playing gives back the voice it is already on rather than
    /// starting again: one track plays on one voice, and one that an earlier cross-fade left fading out
    /// comes back up instead of dying. No voice at all when no pack holds that track or its file was
    /// refused at load.
    /// </summary>
    public Voice Play(NamespacedId id)
    {
        if (!_tracks.TryGetValue(id, out var track))
        {
            mixer.Refuse(SoundRefused.UnknownSound, id, NoPackHoldsIt);
            return default;
        }

        var already = mixer.VoiceOf(track.Track);
        if (!already.Exists)
        {
            return mixer.PlayMusic(track.Track, track.Bus, track.Volume);
        }

        mixer.BringMusicBackUp(already);
        return already;
    }

    /// <summary>
    /// Brings the track <paramref name="id"/> names up from silence over <paramref name="seconds"/> while
    /// every other track playing fades out over the same time, and gives back its voice. Both run for the
    /// fade's whole length and only the new one is left playing. A track that is already playing at its own
    /// volume is left where it is rather than being faded in again, so asking for the track already on is
    /// nothing; one an earlier cross-fade left fading out comes back up from the gain it had reached, so a
    /// caller can come back to a track it is still leaving.
    /// </summary>
    public Voice CrossFadeTo(NamespacedId id, float seconds)
    {
        if (!_tracks.TryGetValue(id, out var track))
        {
            mixer.Refuse(SoundRefused.UnknownSound, id, NoPackHoldsIt);
            FadeOutEverythingBut(default, seconds);
            return default;
        }

        var already = mixer.VoiceOf(track.Track);
        var coming = already.Exists ? already : mixer.PlayMusic(track.Track, track.Bus, track.Volume);
        FadeOutEverythingBut(coming, seconds);
        if (already.Exists)
        {
            // The track the caller is coming back to is partway through the fade out an earlier cross-fade
            // started on it: left alone it would die under the caller who has just asked for it again.
            mixer.BringMusicBackUp(coming);
        }
        else
        {
            mixer.FadeIn(coming, seconds);
        }

        return coming;
    }

    /// <summary>Stops every track and closes every file this load opened.</summary>
    public void Dispose() => Close();

    // Every music voice but one, faded out over the same time the new one comes up in: the quarter cosine
    // the two follow holds the power steady between them (Fade).
    private void FadeOutEverythingBut(Voice coming, float seconds)
    {
        // Backwards, because a fade of no time stops the voice at once and the mixer fills the hole from
        // the end: going down never skips one.
        for (var at = mixer.Playing - 1; at >= mixer.Playing - mixer.PlayingMusic; at--)
        {
            var voice = mixer.PlayingAt(at).Voice;
            if (voice != coming)
            {
                mixer.FadeOut(voice, seconds);
            }
        }
    }

    private void Close()
    {
        foreach (var track in _tracks.Values)
        {
            // The voice first: a track being decoded for a voice that is still playing must not have its
            // file closed underneath it.
            mixer.Stop(mixer.VoiceOf(track.Track));
            track.Track.Dispose();
        }

        _tracks.Clear();
    }

    // A track the load refused is both a content fault, which says the pack, the file and the line, and a
    // refusal the mixer remembers, so an agent reading what is playing sees why a track it asked for is
    // silent without opening the load's report.
    private void Refuse(BoundDef def, ICollection<ContentError> faults, ContentError fault)
    {
        faults.Add(fault);
        mixer.Refuse(SoundRefused.Unplayable, def.Id, fault.Message);
    }

    private void Read(BoundDef def, MusicDef music, ICollection<ContentError> faults)
    {
        if (AudioFile.ReasonItIsNotAFileName(music.File) is { } wrongName)
        {
            Refuse(def, faults, AudioFile.Fault(def, ContentErrorKind.WrongFieldType, "file", wrongName));
            return;
        }

        var volume = (float)music.Volume;
        if (volume is < 0f or > 1f)
        {
            Refuse(def, faults, AudioFile.Fault(
                def, ContentErrorKind.FieldOutOfRange, "volume", "Expected a number from zero to one."));
            return;
        }

        if (mixer.Buses.TheBusOf(def, music.Bus, Buses.MusicBus, out var wrongBus) is not { } bus)
        {
            Refuse(def, faults, wrongBus!);
            return;
        }

        if (Opened(def, music.File, faults) is { } blocks)
        {
            _tracks[def.Id] = new Open(MusicTrack.Of(def.Id, blocks, music.Loops), bus, volume);
        }
    }

    // The def's file open for reading forwards, or nothing at all with the fault that stopped it reported.
    // The stream stays open: the track reads it as it plays and closes it with itself.
    private ISoundBlocks? Opened(BoundDef def, string name, ICollection<ContentError> faults)
    {
        var path = AudioFile.PathOf(def.Id, name);
        var found = lookup.Find(path);
        if (found.Error is { } missing)
        {
            Refuse(def, faults, AudioFile.CouldNotReadAtTheDef(def, path, missing));
            return null;
        }

        var file = found.File!.Value;
        var opened = file.OpenRead();
        if (opened.Error is { } unreadable)
        {
            opened.Dispose();
            Refuse(def, faults, AudioFile.CouldNotRead(def, path, unreadable));
            return null;
        }

        var open = AudioFile.Open(opened.Stream!, name);
        if (open.Refusal is not { } refusal)
        {
            return open.Blocks!;
        }

        Refuse(def, faults, AudioFile.CouldNotPlay(def, file, path, refusal));
        return null;
    }

    // A track ready to play: the open file being decoded ahead, the bus it plays under and its own volume.
    private readonly record struct Open(MusicTrack Track, Bus Bus, float Volume);
}
