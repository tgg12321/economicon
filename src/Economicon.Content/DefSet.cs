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
        var faults = ImmutableArray.CreateBuilder<ContentError>();

        // One place per def declared, filled when the def is checked as its file wrote it or once what a
        // later pack changed and its parent chain were resolved, so the result keeps the order the packs
        // were read in. The records are built in a second pass, once the slots are known (DefBinder).
        var found = new List<CheckedDef?>();

        // Every entry as its pack wrote it, kept until the last pack has been read: an operation acts on
        // the defs the packs before it left (DefOperations), and a def names its parent by ID alone, which
        // a pack read after its own may be the one to declare (DefParents).
        var entries = new List<DefEntry>();

        // Which IDs each pack has mentioned. By pack and not by set: a def or an operation of a later pack
        // acting on one of the same name is how a mod changes the base game, while one pack mentioning one
        // ID twice is a fault.
        var claimed = new Dictionary<(string Pack, NamespacedId Id), ContentLocation>();

        // Which pack was read first, second and so on, so the resolving stage can report its faults in the
        // order the packs were read as every other stage does. By lookup only.
        var readAt = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var file in files.Files)
        {
            readAt.TryAdd(file.Pack.Pack, readAt.Count);
            if (IsADefFile(file.Path) && Parsed(file, readTheFile, faults) is { } read)
            {
                Read(read, binder, claimed, entries, found, faults);
            }
        }

        // Only on a sound set: a def whose own fields are wrong has nothing sound for another def to
        // inherit or for a patch to change, so what every pack did and what every def inherits are resolved
        // once every def's and every patch body's own fields have been checked.
        if (faults.Count == 0)
        {
            Resolve(entries, binder, found, faults);

            // The stage finds its faults in two passes, so they are put back into the order every stage
            // reports in: pack by pack in load order, file by file, and down each file.
            return Bound(
                binder,
                found,
                ContentError.InReadOrder(faults, pack => readAt.GetValueOrDefault(pack, int.MaxValue)));
        }

        return Bound(binder, found, faults.DrainToImmutable());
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

    /// <summary>
    /// The defs that were checked, in the order they were read with the places of those that were not left
    /// out, numbered (<see cref="DefSlots"/>) and then built as records against those numbers.
    /// </summary>
    private static DefSet Bound(
        DefBinder binder, List<CheckedDef?> found, ImmutableArray<ContentError> errors)
    {
        var sound = new List<CheckedDef>(found.Count);
        foreach (var def in found)
        {
            if (def is { } checkedDef)
            {
                sound.Add(checkedDef);
            }
        }

        var slots = DefSlots.Of(sound);
        return new DefSet(binder.Bind(sound, slots), errors, slots);
    }

    private static bool IsADefFile(string path)
        => path.StartsWith(Folder, StringComparison.Ordinal)
        && path.EndsWith(FileSuffix, StringComparison.Ordinal);

    /// <summary>
    /// The entries of one file: a list of records, each naming its def type and its own ID, and each a def
    /// or one of the four things a pack does to a def of an earlier pack.
    /// </summary>
    private static void Read(
        ContentFile file,
        DefBinder binder,
        Dictionary<(string Pack, NamespacedId Id), ContentLocation> claimed,
        List<DefEntry> entries,
        List<CheckedDef?> found,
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

            ReadEntry(written, binder, claimed, entries, found, faults);
        }
    }

    private static void ReadEntry(
        ContentValue written,
        DefBinder binder,
        Dictionary<(string Pack, NamespacedId Id), ContentLocation> claimed,
        List<DefEntry> entries,
        List<CheckedDef?> found,
        ImmutableArray<ContentError>.Builder faults)
    {
        // Without a def type nothing about the entry can be checked, so neither its ID nor its fields are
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

        // Reported at the line the entry opens on, before its fields are checked, so an entry that both
        // mentions an ID its pack has mentioned and is faulty reports the repeat first and the whole load
        // still comes out in line order.
        var taken = TakenAlready(written, typeId, id, claimed, faults);
        if (OperationOf(written, typeId, id, faults) is not { } operation)
        {
            return;
        }

        var parentField = Named(written, ReservedFieldNames.ParentInBytes);
        var inherits = parentField.Kind == ContentValueKind.Member;
        var parent = inherits ? ParentNamedBy(parentField, operation, typeId, id, faults) : null;

        var whole = Checked(binder, typeId, id, operation, inherits, faults);
        if (taken || (inherits && parent is null))
        {
            return;
        }

        // A patch and a remove declare no def of their own, so neither takes a place in the result.
        var slot = -1;
        if (operation.Declares)
        {
            slot = found.Count;
            found.Add(whole);
        }

        entries.Add(new DefEntry(
            typeId, id, operation.Kind, operation.Body, written.Where, parent, slot, whole));
    }

    // Every def that one file holds whole checked as it was read, so a faulted set still tells a modder
    // which of its defs are sound. On a sound set the operations and the parent chains decide which of them
    // are still there at all and which have something merged over them, so the result is emptied and filled
    // again from what they leave; what a def was already checked to stands (DefParents).
    private static void Resolve(
        List<DefEntry> entries,
        DefBinder binder,
        List<CheckedDef?> found,
        ImmutableArray<ContentError>.Builder faults)
    {
        for (var slot = 0; slot < found.Count; slot++)
        {
            found[slot] = null;
        }

        DefParents.Resolve(DefOperations.Of(entries, faults), binder, found, faults);
    }

    /// <summary>
    /// What the entry wrote checked against its def type, in the binding stage, whether it is a def's own
    /// fields or a patch body: every fault of what a file wrote is told where the file wrote it. What a def
    /// that inherits nothing is checked to here stands unless a later pack's operation changes it; null for
    /// everything else, which is checked once the operations and the parent chains are resolved.
    /// </summary>
    private static CheckedDef? Checked(
        DefBinder binder,
        NamespacedId typeId,
        NamespacedId id,
        WrittenOperation operation,
        bool inherits,
        ImmutableArray<ContentError>.Builder faults)
    {
        var fields = new WrittenFields(operation.Body);

        // A def with nothing above it is walked once and not twice, which is what the common def of a pack
        // of twenty thousand is.
        if (operation.Declares && !inherits)
        {
            return binder.Check(typeId, id, fields, faults);
        }

        binder.CheckOwnFields(typeId, id, fields, faults);
        return null;
    }

    /// <summary>
    /// The def a parent field names, or null when the entry may not name one or what the field holds is not
    /// a name at all, both of which are reported: such a def inherits from nothing, and is neither resolved
    /// nor judged as a def that has no parent.
    /// </summary>
    private static DefParent? ParentNamedBy(
        ContentValue member,
        WrittenOperation operation,
        NamespacedId typeId,
        NamespacedId id,
        ImmutableArray<ContentError>.Builder faults)
    {
        var value = member.Child(0);

        // What a def inherits from is written where the def is declared: a patch changes a def's fields and
        // a remove takes it away, and neither says what kind of thing it is (questions.md, A9).
        if (!operation.Declares)
        {
            faults.Add(Fault(ContentErrorKind.WrongFieldType, value.Where,
                $"a '{ReservedFieldNames.NameOf(operation.Kind)}' entry does not say what a def inherits "
                + $"from: write the '{ReservedFieldNames.Parent}' where the def itself is declared",
                [typeId.ToString(), id.ToString(), ReservedFieldNames.Parent]));
            return null;
        }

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
    /// Whether a def or an operation of this pack has already claimed this ID, reporting both places it was
    /// claimed when it has. The repeat is not applied: which of two things of one name was meant is not
    /// knowable (questions.md, A6 of work/m3-defs-binding), so guessing at one is how a pack behaves
    /// differently from what its author saw. The first of the two stays, which costs nothing - a faulted set
    /// loads no defs at all (<see cref="ContentLoad"/>) - and spares a second pass over the pack. The def
    /// type is no part of the claim: one name means one thing in a pack, whatever kind of thing it is, which
    /// is what lets everything else refer to a def by its ID alone. Operations are in the claim with defs,
    /// so a pack neither operates on a def of its own nor on one def twice (questions.md, A10).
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
            $"this pack already mentions a def called '{id}', so which of the two was meant is not knowable",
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
