// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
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

    /// <summary>What a set no stage got as far as the operations of took no def away with.</summary>
    private static readonly FrozenDictionary<NamespacedId, ContentLocation> NothingRemoved =
        FrozenDictionary<NamespacedId, ContentLocation>.Empty;

    /// <summary>What a set no stage got as far as resolving holds no unresolved def of.</summary>
    private static readonly FrozenSet<NamespacedId> NothingUnresolved = FrozenSet<NamespacedId>.Empty;

    /// <summary>A def file read from the pack it is in, which is where every load but the fuzz run reads it.</summary>
    private static readonly Func<PackFile, PackFileResult> ReadFromItsPack = static file => file.Read();

    // Which pack was read first, second and so on, so the faults of the stages after the binding one are
    // reported in the order the packs were read as every other stage's are. By lookup only.
    private readonly IReadOnlyDictionary<string, int> _readAt;

    private DefSet(
        ImmutableArray<BoundDef> defs,
        ImmutableArray<ContentError> errors,
        DefSlots slots,
        IReadOnlyDictionary<NamespacedId, ContentLocation> removed,
        IReadOnlySet<NamespacedId> unresolved,
        IReadOnlyDictionary<string, int> readAt,
        bool resolved)
    {
        Defs = defs;
        Errors = errors;
        Slots = slots;
        Removed = removed;
        Unresolved = unresolved;
        Resolved = resolved;
        _readAt = readAt;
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

    /// <summary>
    /// Where the pack that removed each def that is gone removed it, by the def's ID: the stages after the
    /// load read it to tell a def that was taken away from one nobody ever declared (<see cref="DefReferences"/>).
    /// </summary>
    internal IReadOnlyDictionary<NamespacedId, ContentLocation> Removed { get; }

    /// <summary>
    /// The ID of every def that was declared and could not be resolved - its parent is missing or in a
    /// circle, its chain is too long, or an operation of its own failed - so it is in no slot and in
    /// <see cref="Defs"/> nowhere. The stage after the load skips a reference that names one of these: the
    /// only reason the name answers nothing is a fault already reported against the def itself
    /// (<see cref="DefReferences"/>). Read by lookup only.
    /// </summary>
    internal IReadOnlySet<NamespacedId> Unresolved { get; }

    /// <summary>
    /// Whether the stage that works out what each pack did and what each def inherits ran at all, which
    /// needs every def's own fields sound: without that nothing of stage (c) is worked out, the references
    /// of these defs included (<see cref="ContentLoad"/>).
    /// </summary>
    internal bool Resolved { get; }

    /// <summary>Whether every def of every pack could be read and bound.</summary>
    public bool Ok => Errors.IsEmpty;

    /// <summary>
    /// <paramref name="faults"/> in the order every stage reports in over these packs: pack by pack in load
    /// order, file by file, and down each file. Both lanes of stage (c) report into one builder, so their
    /// faults are put in that order once, over the two together (<see cref="ContentLoad"/>).
    /// </summary>
    internal ImmutableArray<ContentError> InReadOrder(ImmutableArray<ContentError>.Builder faults) =>
        InReadOrder(faults, _readAt);

    /// <summary>
    /// Where in the load order the pack with this ID came, counted over the packs that held a file at all,
    /// and <see cref="int.MaxValue"/> for a pack this load never read. It is what puts anything a stage
    /// gathered pack by pack back into load order.
    /// </summary>
    internal int ReadAt(string pack) => _readAt.GetValueOrDefault(pack, int.MaxValue);

    /// <summary>
    /// Reads and binds the defs of a pack set.
    /// </summary>
    /// <param name="files">
    /// The pack set's files, every pack's in load order: a def in a later pack overrides by ID rather than
    /// by path, so every pack's def files are read and not only the latest at each path.
    /// </param>
    /// <param name="defTypes">The def types this load knows, as the engine, a sample pack and a mod registered them.</param>
    public static DefSet Of(ContentLookup files, DefTypeRegistry defTypes) =>
        Of(files, defTypes, ReadFromItsPack, watch: null);

    /// <summary>The same load watched stage by stage, which is what the loader's memory profile reads.</summary>
    internal static DefSet Of(ContentLookup files, DefTypeRegistry defTypes, ContentStageWatch? watch) =>
        Of(files, defTypes, ReadFromItsPack, watch);

    /// <summary>
    /// The same load with each def file's bytes handed in instead of read from its pack. Opening and reading
    /// a file is the file system's work and not the load's, so the def-file fuzz run reads a case before it
    /// times the load over it and no disk another process has busy can fail a case (progress.md, T11).
    /// </summary>
    internal static DefSet Of(
        ContentLookup files,
        DefTypeRegistry defTypes,
        Func<PackFile, PackFileResult> readTheFile,
        ContentStageWatch? watch = null)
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

        var readAt = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var file in files.Files)
        {
            readAt.TryAdd(file.Pack.Pack, readAt.Count);
            if (IsADefFile(file.Path) && Parsed(file, readTheFile, faults) is { } read)
            {
                Read(read, binder, claimed, entries, found, faults);
            }
        }

        binder.ReleaseNames();

        // A def whose own fields are wrong has nothing sound for another def to inherit or for a patch to
        // change, so what every pack did and what every def inherits are resolved only once every def's and
        // every patch body's own fields have been checked. A name a pack mentioned twice is the one fault
        // that does not stop it: the repeat took neither a place nor an entry (TakenAlready), so what is
        // left is the set the pack would have had without it.
        if (faults.Count != 0 && !ContentError.NothingButANameTwice(faults))
        {
            return Bound(
                binder, found, faults.DrainToImmutable(), NothingRemoved, NothingUnresolved, readAt,
                resolved: false);
        }

        // Sample between checking the files and resolving the operations they declared.
        watch?.Invoke(ContentStage.Binding);

        return ResolvedSet(entries, binder, found, faults, readAt, watch);
    }

    private static DefSet ResolvedSet(
        List<DefEntry> entries,
        DefBinder binder,
        List<CheckedDef?> found,
        ImmutableArray<ContentError>.Builder faults,
        IReadOnlyDictionary<string, int> readAt,
        ContentStageWatch? watch)
    {
        var removed = Resolve(entries, binder, found, faults, out var unresolved);

        // The stage finds its faults in two passes, so they are put back into the order every stage reports
        // in: pack by pack in load order, file by file, and down each file.
        var bound = Bound(binder, found, InReadOrder(faults, readAt), removed, unresolved, readAt, resolved: true);
        if (bound.Ok)
        {
            // Building the records against their slots is the last of the stage's work, so the boundary is
            // after it and not before: a watcher sees the defs the stage hands on.
            watch?.Invoke(ContentStage.Resolving);
        }

        return bound;
    }

    private static ImmutableArray<ContentError> InReadOrder(
        ImmutableArray<ContentError>.Builder faults, IReadOnlyDictionary<string, int> readAt) =>
        ContentError.InReadOrder(faults, pack => readAt.GetValueOrDefault(pack, int.MaxValue));

    /// <summary>
    /// The defs that were checked, in the order they were read with the places of those that were not left
    /// out, numbered (<see cref="DefSlots"/>) and then built as records against those numbers.
    /// </summary>
    private static DefSet Bound(
        DefBinder binder,
        List<CheckedDef?> found,
        ImmutableArray<ContentError> errors,
        IReadOnlyDictionary<NamespacedId, ContentLocation> removed,
        IReadOnlySet<NamespacedId> unresolved,
        IReadOnlyDictionary<string, int> readAt,
        bool resolved)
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
        return new DefSet(binder.Bind(sound, slots), errors, slots, removed, unresolved, readAt, resolved);
    }

    // Every def that one file holds whole checked as it was read, so a faulted set still tells a modder
    // which of its defs are sound. On a sound set the operations and the parent chains decide which of them
    // are still there at all and which have something merged over them, so the result is emptied and filled
    // again from what they leave; what a def was already checked to stands (DefParents).
    private static IReadOnlyDictionary<NamespacedId, ContentLocation> Resolve(
        List<DefEntry> entries,
        DefBinder binder,
        List<CheckedDef?> found,
        ImmutableArray<ContentError>.Builder faults,
        out IReadOnlySet<NamespacedId> unresolved)
    {
        for (var slot = 0; slot < found.Count; slot++)
        {
            found[slot] = null;
        }

        var operations = DefOperations.Of(entries, faults);
        entries.Clear();
        entries.TrimExcess();
        DefParents.Resolve(operations, binder, found, faults);

        // A def that did not resolve has nothing in its place, so it is bound nowhere and the load holds no
        // def of that ID. Which ones those are is what keeps the reference stage from reporting a name that
        // answers nothing only because of a fault already told (DefReferences).
        var left = new HashSet<NamespacedId>();
        foreach (var def in operations.Defs)
        {
            if (found[def.Slot] is null)
            {
                left.Add(def.Id);
            }
        }

        unresolved = left;
        return operations.Removed;
    }
}
