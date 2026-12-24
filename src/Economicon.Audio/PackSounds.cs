// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Audio;

/// <summary>
/// The sounds a content load's packs hold, each playable by ID through one mixer. A sound ID becomes the
/// path <c>audio/&lt;pack&gt;/&lt;file&gt;</c>, which the layered lookup answers with the file from the last
/// pack in the load order that holds it, exactly as <c>PackArt</c> answers a texture. The ID's own pack is
/// part of the path, so a mod replaces a base pack's sound by shipping a file at the same path, and two
/// packs' sounds of the same name never collide.
/// </summary>
/// <remarks>
/// Register <see cref="SoundDef"/> and <see cref="BusDef"/> in the module and pass <see cref="Load"/> to
/// <c>ContentLoad.Of</c> as the one check of the audio content: it builds the bus tree first, because a
/// sound's bus is looked up in it, and then reads the sounds. <see cref="Load"/> reads and decodes every
/// sound, so <see cref="Play"/> never touches a file: the frame thread waits on nothing
/// (goal.md, *Performance*). Music tracks are loaded after these, by <see cref="PackMusic"/>.
/// </remarks>
public sealed class PackSounds(ContentLookup lookup, Mixer mixer)
{
    /// <summary>The folder a pack's sound files live in, under the pack the sound's ID names.</summary>
    public const string Folder = AudioFile.Folder;

    /// <summary>The uncompressed sound file the engine reads, for short sounds kept whole.</summary>
    public const string FileSuffix = AudioFile.Suffix;

    /// <summary>
    /// The compressed sound file the engine reads, which every sound editor exports
    /// (work/engine-audio/progress.md, T5).
    /// </summary>
    public const string CompressedFileSuffix = AudioFile.CompressedSuffix;

    // Said of a play of an ID the content has no sound for. A constant, because a play happens on the frame
    // thread and building a sentence there would allocate; the ID the refusal carries says which sound.
    private const string NoPackHoldsIt =
        "No pack of this load holds a sound of that ID, so nothing was played.";

    private readonly Dictionary<NamespacedId, Playing> _sounds = [];

    /// <summary>Register <see cref="SoundDef"/> under this ID with the host's generated JSON metadata.</summary>
    public static NamespacedId DefType => new("engine:sound");

    /// <summary>
    /// The path a sound's file sits at, which is the path a later pack ships to replace that sound.
    /// </summary>
    public static string PathOf(NamespacedId id, string file) => AudioFile.PathOf(id, file);

    /// <summary>
    /// Builds the load's bus tree (<see cref="Buses.Load"/>), then validates the merged sound defs on the
    /// loading thread and reads each one's file out of the packs, reporting the pack, the file and what was
    /// wrong with anything it cannot play. A fault leaves that sound unplayable, and the mixer remembers it
    /// as a refusal for an agent to read; the rest still load, so one run reports every sound's fault rather
    /// than the first. A tree that could not be built stops the sounds, because every one of them would then
    /// be reported as naming a bus no pack holds, for a mistake the sound did not make.
    /// </summary>
    public void Load(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(faults);

        _sounds.Clear();
        var before = faults.Count;
        mixer.Buses.Load(defs, faults);
        if (faults.Count > before)
        {
            return;
        }

        foreach (var def in defs)
        {
            if (def.Value is SoundDef sound)
            {
                Read(def, sound, faults);
            }
        }
    }

    /// <summary>
    /// Plays the sound <paramref name="id"/> names, at the volume, pitch and looping its def asked for, and
    /// gives back the voice. No voice at all when no pack holds that sound or its file was refused at load:
    /// a sound the content never had is silence, never a fault on the frame thread.
    /// </summary>
    public Voice Play(NamespacedId id)
    {
        if (_sounds.TryGetValue(id, out var sound))
        {
            return mixer.Play(sound.Sound, sound.Bus, sound.Volume, sound.Pitch, sound.Loops);
        }

        mixer.Refuse(SoundRefused.UnknownSound, id, NoPackHoldsIt);
        return default;
    }

    private void Read(BoundDef def, SoundDef sound, ICollection<ContentError> faults)
    {
        if (AudioFile.ReasonItIsNotAFileName(sound.File) is { } wrongName)
        {
            Refuse(def, faults, AudioFile.Fault(def, ContentErrorKind.WrongFieldType, "file", wrongName));
            return;
        }

        var volume = (float)sound.Volume;
        if (volume is < 0f or > 1f)
        {
            Refuse(def, faults, AudioFile.Fault(
                def, ContentErrorKind.FieldOutOfRange, "volume", "Expected a number from zero to one."));
            return;
        }

        var pitch = (float)sound.Pitch;
        if (pitch < Mixer.SlowestPitch || pitch > Mixer.FastestPitch)
        {
            Refuse(def, faults, AudioFile.Fault(
                def,
                ContentErrorKind.FieldOutOfRange,
                "pitch",
                FormattableString.Invariant(
                    $"Expected a number from {Mixer.SlowestPitch} to {Mixer.FastestPitch}.")));
            return;
        }

        if (mixer.Buses.TheBusOf(def, sound.Bus, Buses.DefaultBus, out var wrongBus) is not { } bus)
        {
            Refuse(def, faults, wrongBus!);
            return;
        }

        if (SamplesOf(def, sound.File, faults) is { } samples)
        {
            _sounds[def.Id] = new Playing(samples with { Id = def.Id }, bus, volume, pitch, sound.Loops);
        }
    }

    // A sound the load refused is both a content fault, which says the pack, the file and the line, and a
    // refusal the mixer remembers, so an agent reading what is playing sees why a sound it asked for is
    // silent without opening the load's report (work/engine-audio/progress.md, T4).
    private void Refuse(BoundDef def, ICollection<ContentError> faults, ContentError fault)
    {
        faults.Add(fault);
        mixer.Refuse(SoundRefused.Unplayable, def.Id, fault.Message);
    }

    // The sound a def's file holds, or nothing at all with the fault that stopped it reported: the file is
    // found over the load order, read out of whichever pack answered, and decoded.
    private Sound? SamplesOf(BoundDef def, string name, ICollection<ContentError> faults)
    {
        var path = AudioFile.PathOf(def.Id, name);
        var found = lookup.Find(path);
        if (found.Error is { } missing)
        {
            Refuse(def, faults, AudioFile.CouldNotReadAtTheDef(def, path, missing));
            return null;
        }

        var file = found.File!.Value;

        // Read out of the open file rather than out of its bytes, whichever format it is: a sound a voice
        // starts without waiting must be samples before the frame thread asks for it, but the engine need
        // never hold both the file's bytes and the samples (work/engine-audio/progress.md, T5).
        using var opened = file.OpenRead();
        if (opened.Error is { } unreadable)
        {
            Refuse(def, faults, AudioFile.CouldNotRead(def, path, unreadable));
            return null;
        }

        var read = name.EndsWith(CompressedFileSuffix, StringComparison.Ordinal)
            ? OggVorbis.Read(opened.Stream!)
            : Wav.Read(opened.Stream!);
        if (read.Refusal is not { } refusal)
        {
            return read.Sound;
        }

        Refuse(def, faults, AudioFile.CouldNotPlay(def, file, path, refusal));
        return null;
    }

    // A sound ready to play: its samples, the bus it plays under and the def's own volume, pitch and looping.
    private readonly record struct Playing(Sound Sound, Bus Bus, float Volume, float Pitch, bool Loops);
}
