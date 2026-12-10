// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Every def of a pack set, read and bound to the record types the def types were registered with: the one
/// call a game makes after its packs are open, and the one a mod's defs go through as well (design principle
/// 3). A def that names a parent is bound from its resolved form, once every def's own fields have been
/// checked (<see cref="DefParents"/>). A fault in one def or one file stops neither the rest of the file nor
/// the pack's other files, so one run tells a modder everything that is wrong (design section 7).
/// </summary>
public sealed partial class DefSet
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

    private DefSet(ImmutableArray<BoundDef> defs, ImmutableArray<ContentError> errors)
    {
        Defs = defs;
        Errors = errors;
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
        var faults = ImmutableArray.CreateBuilder<ContentError>();

        // One place per def read, filled when the def binds, so the result keeps the order the packs were
        // read in whether a def bound as its file wrote it or only once its parent chain was resolved.
        var bound = new List<BoundDef?>();

        // Every def as its pack declared it, kept until the last pack has been read: a def names its parent
        // by ID alone, and the def it names may be declared in a pack read after its own (DefParents).
        var declared = new List<DeclaredDef>();

        // Which IDs each pack has claimed. By pack and not by set: a def of a later pack standing in for one
        // of the same name is how a mod changes the base game, while one pack naming two defs the same is a
        // fault.
        var claimed = new Dictionary<(string Pack, NamespacedId Id), ContentLocation>();
        foreach (var file in files.Files)
        {
            if (IsADefFile(file.Path) && Parsed(file, readTheFile, faults) is { } read)
            {
                Read(read, binder, claimed, declared, bound, faults);
            }
        }

        // Only on a sound set: a def whose own fields are wrong has nothing sound for another def to
        // inherit, so what every def inherits is resolved once every def's own fields have bound.
        if (faults.Count == 0)
        {
            DefParents.Resolve(declared, binder, bound, faults);
        }

        return new DefSet(Bound(bound), faults.DrainToImmutable());
    }

    /// <summary>
    /// One def file read into its position tree, or null when it could not be: the one fault that stopped
    /// the read is reported, and nothing after it, because a file nobody can parse has no defs to report
    /// anything else about and the pack's other files are still read.
    /// </summary>
    private static ContentFile? Parsed(
        PackFile file,
        Func<PackFile, PackFileResult> readTheFile,
        ImmutableArray<ContentError>.Builder faults)
    {
        var (bytes, cannotRead) = readTheFile(file);
        if (cannotRead is not null)
        {
            faults.Add(FoundHere(cannotRead));
            return null;
        }

        var (read, broken) = ContentReader.Read(file.Pack.Pack, file.Path, bytes);
        if (broken is not null)
        {
            faults.Add(FoundHere(broken));
            return null;
        }

        return read;
    }

    /// <summary>The defs that bound, in the order they were read, with the places of those that did not left out.</summary>
    private static ImmutableArray<BoundDef> Bound(List<BoundDef?> bound)
    {
        var defs = ImmutableArray.CreateBuilder<BoundDef>(bound.Count);
        foreach (var def in bound)
        {
            if (def is not null)
            {
                defs.Add(def);
            }
        }

        return defs.ToImmutable();
    }

    private static bool IsADefFile(string path)
        => path.StartsWith(Folder, StringComparison.Ordinal)
        && path.EndsWith(FileSuffix, StringComparison.Ordinal);

    /// <summary>The defs of one file: a list of records, each naming its def type and its own ID.</summary>
    private static void Read(
        ContentFile file,
        DefBinder binder,
        Dictionary<(string Pack, NamespacedId Id), ContentLocation> claimed,
        List<DeclaredDef> declared,
        List<BoundDef?> bound,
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

            Bind(written, binder, claimed, declared, bound, faults);
        }
    }

    private static void Bind(
        ContentValue written,
        DefBinder binder,
        Dictionary<(string Pack, NamespacedId Id), ContentLocation> claimed,
        List<DeclaredDef> declared,
        List<BoundDef?> bound,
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
        var taken = TakenAlready(written, typeId, id, claimed, faults);
        var slot = bound.Count;
        bound.Add(null);
        var parentField = Named(written, ReservedFieldNames.ParentInBytes);
        if (parentField.Kind == ContentValueKind.Member)
        {
            // A def that names a parent is checked against its def type here and bound once its chain is
            // resolved: what it leaves out may come from its parent (DefParents).
            var parent = ParentNamedBy(parentField, typeId, id, faults);
            binder.CheckOwnFields(typeId, id, new WrittenFields(written), faults);
            if (parent is { } named && !taken)
            {
                declared.Add(new DeclaredDef(typeId, id, written, named, slot));
            }

            return;
        }

        var whole = binder.Bind(typeId, id, new WrittenFields(written), faults);
        if (whole is null || taken)
        {
            return;
        }

        bound[slot] = whole;
        declared.Add(new DeclaredDef(typeId, id, written, null, slot));
    }

    /// <summary>
    /// The def a parent field names, or null when what it holds is not a name at all, which is reported:
    /// such a def inherits from nothing, and is neither resolved nor judged as a def that has no parent.
    /// </summary>
    private static DefParent? ParentNamedBy(
        ContentValue member,
        NamespacedId typeId,
        NamespacedId id,
        ImmutableArray<ContentError>.Builder faults)
    {
        var value = member.Child(0);
        if (value.Kind != ContentValueKind.Text || NamespacedId.ReasonItIsNotAnId(value.Text) is not null)
        {
            faults.Add(Fault(ContentErrorKind.WrongFieldType, value.Where,
                $"the '{ReservedFieldNames.Parent}' of a def names another def of its own type, as text of "
                + "the form 'pack:name'",
                [typeId.ToString(), id.ToString(), ReservedFieldNames.Parent]));
            return null;
        }

        return new DefParent(new NamespacedId(value.Text), value.Where);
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
        Dictionary<(string Pack, NamespacedId Id), ContentLocation> claimed,
        ImmutableArray<ContentError>.Builder faults)
    {
        var where = written.Where;
        if (!claimed.TryGetValue((where.Pack, id), out var first))
        {
            claimed.Add((where.Pack, id), where);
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
    /// A fault the file reader found, told as this stage's: a def file's bytes and its JSON are read here,
    /// on behalf of the defs, and not when the pack was opened, so a run reports one stage's faults and not
    /// two stages' at once.
    /// </summary>
    private static ContentError FoundHere(ContentError fault) => fault with { Stage = ContentStage.Binding };

}
