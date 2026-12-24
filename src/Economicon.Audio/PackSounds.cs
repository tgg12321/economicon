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
/// (goal.md, *Performance*).
/// </remarks>
public sealed class PackSounds(ContentLookup lookup, Mixer mixer)
{
    /// <summary>The folder a pack's sound files live in, under the pack the sound's ID names.</summary>
    public const string Folder = "audio/";

    /// <summary>The uncompressed sound file the engine reads, for short sounds kept whole.</summary>
    public const string FileSuffix = ".wav";

    /// <summary>
    /// The compressed sound file the engine reads, which every sound editor exports
    /// (work/engine-audio/progress.md, T5).
    /// </summary>
    public const string CompressedFileSuffix = ".ogg";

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
    public static string PathOf(NamespacedId id, string file) => $"{Folder}{id.Pack}/{file}";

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

    // A file name, not a path: a sound's folder is the one its own ID names, so a def that reached out of
    // it with a folder or '..' would break the override rule the whole lookup rests on.
    private static string? ReasonItIsNotAFileName(string file) => file switch
    {
        "" => "Expected a sound file name.",
        _ when file.AsSpan().ContainsAny('/', '\\') => $"'{file}' names a folder; expected a file name alone.",
        _ when !file.EndsWith(FileSuffix, StringComparison.Ordinal)
            && !file.EndsWith(CompressedFileSuffix, StringComparison.Ordinal) =>
            $"'{file}' is not a {FileSuffix} or {CompressedFileSuffix} file, which is all the engine reads.",
        _ => null,
    };

    // The fault the lookup gave, with its kind and its place kept; only the sentence grows, to name the
    // sound that wanted the file and the path its ID asked for.
    private static ContentError Refused(BoundDef def, string path, ContentError error) =>
        Refused(def, path, error, error.Stage, error.Where);

    // The same fault moved onto the def's own file field. No pack holds a file that is missing, so the place
    // to fix is the line that asked for it (.claude/rules/moddability.md: a fault reports the pack, the file
    // and the line), and the path nothing holds stays in the sentence.
    private static ContentError RefusedAtTheDef(BoundDef def, string path, ContentError error) =>
        Refused(def, path, error, ContentStage.Checks, def.WhereOf("file") ?? def.Where);

    private static ContentError Refused(
        BoundDef def, string path, ContentError error, ContentStage stage, ContentLocation where) =>
        new(error.Kind, stage, where, $"Could not read the sound '{def.Id}' at {path}: {error.Message}")
        {
            Also = error.Also,
            Ids = error.Ids,
        };

    private static ContentError Fault(BoundDef def, ContentErrorKind kind, string field, string message) =>
        new(kind, ContentStage.Checks, def.WhereOf(field) ?? def.Where, $"Sound '{def.Id}', {field}: {message}")
        {
            Ids = [def.TypeId.ToString(), def.Id.ToString(), field],
        };

    private void Read(BoundDef def, SoundDef sound, ICollection<ContentError> faults)
    {
        if (ReasonItIsNotAFileName(sound.File) is { } wrongName)
        {
            Refuse(def, faults, Fault(def, ContentErrorKind.WrongFieldType, "file", wrongName));
            return;
        }

        var volume = (float)sound.Volume;
        if (volume is < 0f or > 1f)
        {
            Refuse(def, faults, Fault(
                def, ContentErrorKind.FieldOutOfRange, "volume", "Expected a number from zero to one."));
            return;
        }

        var pitch = (float)sound.Pitch;
        if (pitch < Mixer.SlowestPitch || pitch > Mixer.FastestPitch)
        {
            Refuse(def, faults, Fault(
                def,
                ContentErrorKind.FieldOutOfRange,
                "pitch",
                FormattableString.Invariant(
                    $"Expected a number from {Mixer.SlowestPitch} to {Mixer.FastestPitch}.")));
            return;
        }

        if (TheBusOf(def, sound.Bus, faults) is not { } bus)
        {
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

    // The bus the sound plays under: the one its def names, or the bus a sound that names none plays on
    // (Buses.DefaultBus). Nothing at all, with the fault reported, when this load holds no such bus - a
    // sound with no bus would escape every volume a player sets.
    private Bus? TheBusOf(BoundDef def, string? named, ICollection<ContentError> faults)
    {
        if (named is not null && NamespacedId.ReasonItIsNotAnId(named) is { } wrong)
        {
            Refuse(def, faults, Fault(def, ContentErrorKind.WrongFieldType, "bus", wrong));
            return null;
        }

        var id = named is null ? Buses.DefaultBus : new NamespacedId(named);
        var bus = mixer.Buses.Find(id);
        if (bus.Exists)
        {
            return bus;
        }

        Refuse(def, faults, Fault(
            def,
            ContentErrorKind.FieldOutOfRange,
            "bus",
            named is null
                ? $"No pack holds a bus '{id}', which is the bus a sound that names none plays on."
                : $"No pack holds a bus '{id}'."));
        return null;
    }

    // The sound a def's file holds, or nothing at all with the fault that stopped it reported: the file is
    // found over the load order, read out of whichever pack answered, and decoded.
    private Sound? SamplesOf(BoundDef def, string name, ICollection<ContentError> faults)
    {
        var path = PathOf(def.Id, name);
        var found = lookup.Find(path);
        if (found.Error is { } missing)
        {
            Refuse(def, faults, RefusedAtTheDef(def, path, missing));
            return null;
        }

        var file = found.File!.Value;

        return name.EndsWith(CompressedFileSuffix, StringComparison.Ordinal)
            ? Compressed(def, file, path, faults)
            : Uncompressed(def, file, path, faults);
    }

    // A WAVE file, read whole: it is already the samples, so nothing is saved by reading it in pieces.
    private Sound? Uncompressed(
        BoundDef def, PackFile file, string path, ICollection<ContentError> faults)
    {
        var bytes = file.Read();
        if (bytes.Error is not { } unreadable)
        {
            return Decoded(def, file, path, faults, Wav.Read(bytes.Bytes.Span));
        }

        Refuse(def, faults, Refused(def, path, unreadable));
        return null;
    }

    // A compressed file, decoded block by block out of the open file: a sound a voice starts without waiting
    // must be samples before the frame thread asks for it, but the engine need never hold both the packed
    // bytes and the samples (work/engine-audio/progress.md, T5).
    private Sound? Compressed(
        BoundDef def, PackFile file, string path, ICollection<ContentError> faults)
    {
        using var opened = file.OpenRead();
        if (opened.Error is not { } unreadable)
        {
            return Decoded(def, file, path, faults, OggVorbis.Read(opened.Stream!));
        }

        Refuse(def, faults, Refused(def, path, unreadable));
        return null;
    }

    // What a reader gave: the sound, or the fault its refusal becomes, named with the sound that wanted the
    // file and the pack the file came from.
    private Sound? Decoded(
        BoundDef def, PackFile file, string path, ICollection<ContentError> faults, SoundRead read)
    {
        if (read.Refusal is not { } refusal)
        {
            return read.Sound;
        }

        Refuse(def, faults, new ContentError(
            ContentErrorKind.FileUnreadable,
            ContentStage.Checks,
            new ContentLocation(file.Pack.Pack, path, 0, 0),
            $"Could not play the sound '{def.Id}' at {path}: {refusal}.")
        {
            Ids = [def.TypeId.ToString(), def.Id.ToString(), "file"],
        });
        return null;
    }

    // A sound ready to play: its samples, the bus it plays under and the def's own volume, pitch and looping.
    private readonly record struct Playing(Sound Sound, Bus Bus, float Volume, float Pitch, bool Loops);
}
