// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Every def of a pack set, read and bound to the record types the def types were registered with: the one
/// call a game makes after its packs are open, and the one a mod's defs go through as well (design principle
/// 3). A fault in one def or one file stops neither the rest of the file nor the pack's other files, so one
/// run tells a modder everything that is wrong (design section 7).
/// </summary>
public sealed class DefSet
{
    /// <summary>
    /// The folder a pack's def files live in. A pack's other files - text, layouts, art - are read by
    /// whatever owns them, so def loading reads only what is under here.
    /// </summary>
    public const string Folder = "defs/";

    /// <summary>
    /// The most items one list field may hold. A def is one thing, and a list in it names the handful of
    /// other things it relates to: the longest list anything in this repo writes is 3 items (the sample base
    /// pack) and the <c>content-read</c> shape writes none longer, so this is three orders of magnitude past
    /// what content needs while bounding what one def hands to the deserializer - 4096 numbers is some 20 kB
    /// - so no single def of an untrusted pack can drive that buffer into the megabytes (design section 8).
    /// </summary>
    public const int MaxListLength = 4096;

    /// <summary>
    /// The most bytes one text field may hold, counted as the file wrote them. Text fields hold a label, a
    /// key into a text table, or rule text a later child parses; the longest in this repo is 31 characters,
    /// so 8 kB is a couple of pages of prose and still bounds what one value copies across. Bytes rather
    /// than characters because that is what the reader counted and what the memory costs, and for the ASCII
    /// a content file is almost all of the two are the same number.
    /// </summary>
    public const int MaxTextBytes = 8192;

    private const string FileSuffix = ".json";

    private DefSet(ImmutableArray<BoundDef> defs, ImmutableArray<ContentError> errors, DefSlots slots)
    {
        Defs = defs;
        Errors = errors;
        Slots = slots;
    }

    /// <summary>
    /// Every def that bound, in the order they were read: pack by pack in load order, file by file, and
    /// def by def down each file.
    /// </summary>
    public ImmutableArray<BoundDef> Defs { get; }

    /// <summary>
    /// Every fault, in the order they were found, which is that same order: pack, file, def, field. A def
    /// with a fault is not in <see cref="Defs"/> at all.
    /// </summary>
    public ImmutableArray<ContentError> Errors { get; }

    /// <summary>
    /// The dense ID every def of the load got, worked out between the two passes because a reference field
    /// holds the dense ID of its target. The database of the load is filled from these.
    /// </summary>
    internal DefSlots Slots { get; }

    /// <summary>Whether every def of every pack could be read and bound.</summary>
    public bool Ok => Errors.IsEmpty;

    /// <summary>
    /// Reads and binds the defs of a pack set.
    /// </summary>
    /// <param name="files">
    /// The pack set's files, every pack's in load order: a def in a later pack overrides by ID rather than
    /// by path, so every pack's def files are read and not only the latest at each path.
    /// </param>
    /// <param name="defTypes">The def types this load knows, as the engine, a sample pack and a mod registered them.</param>
    public static DefSet Of(ContentLookup files, DefTypeRegistry defTypes) =>
        Of(files, defTypes, static file => file.Read());

    /// <summary>
    /// The same load with each def file's bytes handed in instead of read from its pack. Opening and reading
    /// a file is the file system's work and not the load's, so the def-file fuzz run reads a case before it
    /// times the load over it and no disk another process has busy can fail a case (progress.md, T11).
    /// </summary>
    internal static DefSet Of(
        ContentLookup files,
        DefTypeRegistry defTypes,
        Func<PackFile, PackFileResult> readTheFile)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(defTypes);

        using var binder = defTypes.Binder();

        // The first pass checks every def against its def type and keeps what it wrote; the second builds
        // the records, once the slots are known (DefBinder).
        var sound = new List<CheckedDef>();
        var faults = ImmutableArray.CreateBuilder<ContentError>();

        // Where each pack's defs were declared. By pack and not by set: a def of a later pack overriding one
        // of the same name is how a mod changes the base game, and resolving that is m3-defs-database's.
        var declared = new Dictionary<(string Pack, NamespacedId Id), ContentLocation>();
        foreach (var file in files.Files)
        {
            if (!IsADefFile(file.Path))
            {
                continue;
            }

            var (bytes, cannotRead) = readTheFile(file);
            if (cannotRead is not null)
            {
                faults.Add(FoundHere(cannotRead));
                continue;
            }

            var (read, broken) = ContentReader.Read(file.Pack.Pack, file.Path, bytes);
            if (broken is not null)
            {
                // The one fault that stopped the read, and nothing after it: a file nobody can parse has no
                // defs to report anything else about, and the pack's other files are still read.
                faults.Add(FoundHere(broken));
                continue;
            }

            Read(read!, binder, declared, sound, faults);
        }

        var slots = DefSlots.Of(sound);
        return new DefSet(binder.Bind(sound, slots), faults.DrainToImmutable(), slots);
    }

    private static bool IsADefFile(string path)
        => path.StartsWith(Folder, StringComparison.Ordinal)
        && path.EndsWith(FileSuffix, StringComparison.Ordinal);

    /// <summary>The defs of one file: a list of records, each naming its def type and its own ID.</summary>
    private static void Read(
        ContentFile file,
        DefBinder binder,
        Dictionary<(string Pack, NamespacedId Id), ContentLocation> declared,
        List<CheckedDef> defs,
        ImmutableArray<ContentError>.Builder faults)
    {
        var all = file.Root;
        if (all.Kind != ContentValueKind.Array)
        {
            faults.Add(Fault(ContentErrorKind.WrongFieldType, all.Where,
                "a def file holds a list of defs, in square brackets", []));
            return;
        }

        for (var at = 0; at < all.ChildCount; at++)
        {
            var written = all.Child(at);
            if (written.Kind != ContentValueKind.Record)
            {
                faults.Add(Fault(ContentErrorKind.WrongFieldType, written.Where,
                    "a def is a record of fields, in braces", []));
                continue;
            }

            Bind(written, binder, declared, defs, faults);
        }
    }

    private static void Bind(
        ContentValue written,
        DefBinder binder,
        Dictionary<(string Pack, NamespacedId Id), ContentLocation> declared,
        List<CheckedDef> defs,
        ImmutableArray<ContentError>.Builder faults)
    {
        // Without a def type nothing about the def can be checked, so neither its ID nor its fields are
        // reported as well: an error of one of these is never the cause of another.
        if (TypeOf(written, binder, faults) is not { } typeId)
        {
            return;
        }

        if (NamedBy(written, ReservedFieldNames.IdInBytes, ReservedFieldNames.Id, [typeId.ToString()], faults)
            is not { } id)
        {
            return;
        }

        // Reported at the line the def opens on, before its fields are checked, so a def that is both a
        // repeat and faulty reports the repeat first and the whole load still comes out in line order.
        var taken = TakenAlready(written, typeId, id, declared, faults);

        var sound = binder.Check(typeId, id, new WrittenFields(written), faults);
        if (sound is not null && !taken)
        {
            defs.Add(sound.Value);
        }
    }

    /// <summary>
    /// Whether a def of this pack has already claimed this ID, reporting both places it was claimed when it
    /// has. The repeat is not bound: which of two things of one name was meant is not knowable (questions.md,
    /// A6 of work/m3-defs-binding), so guessing at one is how a pack behaves differently from what its
    /// author saw. The first of the two stays bound, which costs nothing - a faulted set loads no defs at all
    /// (<see cref="ContentLoad"/>) - and spares a second pass over the pack. The def type is no part of the
    /// claim: one name means one thing in a pack, whatever kind of thing it is, which is what lets everything
    /// else refer to a def by its ID alone.
    /// </summary>
    private static bool TakenAlready(
        ContentValue written,
        NamespacedId typeId,
        NamespacedId id,
        Dictionary<(string Pack, NamespacedId Id), ContentLocation> declared,
        ImmutableArray<ContentError>.Builder faults)
    {
        var where = written.Where;
        if (!declared.TryGetValue((where.Pack, id), out var first))
        {
            declared.Add((where.Pack, id), where);
            return false;
        }

        var repeat = Fault(
            ContentErrorKind.DefIdTwiceInPack,
            where,
            $"this pack already has a def called '{id}', so which of the two was meant is not knowable",
            [typeId.ToString(), id.ToString()]);
        faults.Add(repeat with { Also = first });
        return true;
    }

    /// <summary>
    /// The def type a def names, or null when it has none the load can bind a def to. The bytes the file
    /// wrote are matched against the registered type IDs first, so a def of a def type the load knows costs
    /// neither a string nor an ID of its own (progress.md, T10); anything else goes the long way, where a
    /// name that is not an ID at all and an ID nobody registered are told apart.
    /// </summary>
    private static NamespacedId? TypeOf(
        ContentValue written, DefBinder binder, ImmutableArray<ContentError>.Builder faults)
    {
        var named = Named(written, ReservedFieldNames.TypeInBytes);
        if (named.Kind == ContentValueKind.Member
            && named.Child(0) is { Kind: ContentValueKind.Text } text
            && binder.TryTypeNamed(text.RawText, out var known))
        {
            return known;
        }

        // Not a type this load can bind a def to. NamedBy says what is wrong with the field itself, and
        // what it accepts is a well-formed ID, so what is left here is an ID nobody registered.
        if (NamedBy(written, ReservedFieldNames.TypeInBytes, ReservedFieldNames.Type, [], faults)
            is not { } typeId)
        {
            return null;
        }

        if (binder.Knows(typeId))
        {
            return typeId;
        }

        faults.Add(Fault(
            ContentErrorKind.UnknownDefType,
            named.Child(0).Where,
            $"no def type '{typeId}' is registered, so nothing says what fields a def of it has",
            [typeId.ToString()]));
        return null;
    }

    /// <summary>
    /// The ID a def writes in one of the two fields the loader reads off every def, or null when it is not
    /// there or is not an ID.
    /// </summary>
    private static NamespacedId? NamedBy(
        ContentValue written,
        ReadOnlySpan<byte> fieldInBytes,
        string field,
        ImmutableArray<string> ids,
        ImmutableArray<ContentError>.Builder faults)
    {
        var member = Named(written, fieldInBytes);
        if (member.Kind != ContentValueKind.Member)
        {
            faults.Add(Fault(ContentErrorKind.MissingField, written.Where,
                $"every def says what it is in a '{field}' field, and this one has none", [.. ids, field]));
            return null;
        }

        var value = member.Child(0);
        if (value.Kind != ContentValueKind.Text)
        {
            faults.Add(Fault(ContentErrorKind.WrongFieldType, value.Where,
                $"the '{field}' of a def is text of the form 'pack:name'", [.. ids, field]));
            return null;
        }

        var text = value.Text;
        if (NamespacedId.ReasonItIsNotAnId(text) is { } reason)
        {
            faults.Add(Fault(ContentErrorKind.WrongFieldType, value.Where,
                $"'{text}' is not a name of the form 'pack:name': {reason}", [.. ids, field]));
            return null;
        }

        return new NamespacedId(text);
    }

    // By the file's own bytes: every def is scanned for both of the loader's fields, so a string per
    // member name scanned is tens of thousands of strings a load (progress.md, T10).
    private static ContentValue Named(ContentValue written, ReadOnlySpan<byte> field)
    {
        for (var at = 0; at < written.ChildCount; at++)
        {
            var member = written.Child(at);
            if (member.RawText.SequenceEqual(field))
            {
                return member;
            }
        }

        return default;
    }

    private static ContentError Fault(
        ContentErrorKind kind, ContentLocation where, string message, ImmutableArray<string> ids) =>
        new(kind, ContentStage.Binding, where, message) { Ids = ids };

    /// <summary>
    /// A fault the file reader found, told as this stage's: a def file's bytes and its JSON are read here,
    /// on behalf of the defs, and not when the pack was opened, so a run reports one stage's faults and not
    /// two stages' at once.
    /// </summary>
    private static ContentError FoundHere(ContentError fault) => fault with { Stage = ContentStage.Binding };
}
