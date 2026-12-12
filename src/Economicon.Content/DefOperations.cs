// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// What every pack did to the defs of the packs before it: each entry of each def file in load order, and
/// within a pack in ordinal file path order, acts on the defs as they stand after every earlier pack
/// (goal.md, "Operations across packs"). A def with a new ID is added, a def with an ID an earlier pack
/// declared replaces it whole, a patch writes the fields it names over it, and a remove takes it out.
/// </summary>
/// <remarks>
/// Inheritance is resolved after all of this, not pack by pack (questions.md, A4), so a patch to a parent
/// reaches every child that does not set that field itself.
/// <para>
/// One pack mentions a def ID once: declaring it twice is <see cref="DefSet"/>'s own fault, and an operation
/// on a def of one's own pack is refused there too, so nothing here depends on the order two entries of one
/// pack are read in beyond the order the result comes out in.
/// </para>
/// </remarks>
internal sealed class DefOperations
{
    // The defs as they stand, by the ID everything names them by. Read and written by lookup only: what
    // order a dictionary holds its keys in never decides anything here, and the result is built by walking
    // the entries instead (InSlotOrder).
    private readonly Dictionary<NamespacedId, DeclaredDef> _now;

    // Where each def that is gone was removed, so an operation on it, and a def that names it as its
    // parent, can say which pack took it away rather than only that it is not there.
    private readonly Dictionary<NamespacedId, ContentLocation> _removed = [];

    private readonly ICollection<ContentError> _faults;

    private DefOperations(int entries, ICollection<ContentError> faults)
    {
        _now = new Dictionary<NamespacedId, DeclaredDef>(entries);
        _faults = faults;
    }

    /// <summary>
    /// Every pack's entries applied in the order they were read, giving the defs that are left in the order
    /// the packs declared them. What no operation could be applied to is reported to
    /// <paramref name="faults"/>.
    /// </summary>
    public static DefOperations Of(List<DefEntry> entries, ICollection<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var operations = new DefOperations(entries.Count, faults);
        foreach (var entry in entries)
        {
            operations.Apply(entry);
        }

        operations.Defs = operations.InSlotOrder(entries);
        return operations;
    }

    /// <summary>
    /// The defs that are left, in the order the entry that declared each one was read: pack by pack in load
    /// order, file by file, and entry by entry down each file.
    /// </summary>
    public List<DeclaredDef> Defs { get; private set; } = [];

    /// <summary>
    /// Where the pack that removed each def that is gone removed it, by the def's ID. Read by lookup only,
    /// here and in the stages that run after the load: an entry is in it whether or not a later pack
    /// brought the def back (questions.md, A12), so a caller asks it only once the def is known to be
    /// missing.
    /// </summary>
    public IReadOnlyDictionary<NamespacedId, ContentLocation> Removed => _removed;

    private void Apply(DefEntry entry)
    {
        if (entry.Operation == DefOperation.Add)
        {
            AddNew(entry);
            return;
        }

        if (entry.Operation == DefOperation.Declare)
        {
            // A def of a later pack standing in for one of the same ID is how a mod changes the base game
            // (goal.md, "Decisions already made"), so a repeated ID across packs is a replacement and not
            // a repeat.
            if (!_now.TryGetValue(entry.Id, out var standing) || !OfAnotherType(entry, standing))
            {
                Declare(entry);
            }

            return;
        }

        Change(entry);
    }

    private void AddNew(DefEntry entry)
    {
        if (_now.TryGetValue(entry.Id, out var already))
        {
            _faults.Add(Fault(
                ContentErrorKind.DefIdAlreadyDeclared,
                entry.Where,
                $"this entry adds '{entry.Id}' as a def that is new, and the pack '{already.Fields.Where.Pack}' "
                + "has already declared one of that name",
                entry) with
            { Also = already.Fields.Where });
            return;
        }

        Declare(entry);
    }

    // The three operations that need the def to be there already: a replace, a patch and a remove.
    private void Change(DefEntry entry)
    {
        if (!_now.TryGetValue(entry.Id, out var standing))
        {
            _faults.Add(NotThere(entry));
            return;
        }

        if (OfAnotherType(entry, standing))
        {
            return;
        }

        switch (entry.Operation)
        {
            case DefOperation.Replace:
                Declare(entry);
                return;
            case DefOperation.Patch:
                Patch(entry, standing);
                return;
            default:
                _now.Remove(entry.Id);
                _removed[entry.Id] = entry.Where;
                return;
        }
    }

    private void Declare(DefEntry entry) => _now[entry.Id] = new DeclaredDef(
        entry.TypeId, entry.Id, new WrittenFields(entry.Body), entry.Parent, entry.Slot, entry.Whole);

    // At the line of the def being patched, so a field its patched form lacks is reported where the def is
    // written and not in the file of a mod that only touched one of its fields.
    private void Patch(DefEntry entry, DeclaredDef standing)
    {
        if (MergedFields.Of(
                standing.Fields.Where, standing.Fields, new WrittenFields(entry.Body), _faults) is { } merged)
        {
            // Whatever the def bound to in the binding stage is no longer what it says, so its patched form
            // is what binds.
            _now[entry.Id] = standing with { Fields = new WrittenFields(merged), Whole = null };
        }
    }

    // With the operation among the IDs as well as in the sentence, so a tool reading the JSON knows which
    // of the four was written without reading the message (goal.md, "Precise errors, stage (c)").
    private ContentError NotThere(DefEntry entry)
    {
        var operation = ReservedFieldNames.NameOf(entry.Operation);
        var told = _removed.TryGetValue(entry.Id, out var gone)
            ? Fault(
                ContentErrorKind.OperationOnMissingDef,
                entry.Where,
                $"this entry would {operation} '{entry.Id}', and the pack '{gone.Pack}' removed it",
                entry) with
            { Also = gone }
            : Fault(
                ContentErrorKind.OperationOnMissingDef,
                entry.Where,
                $"this entry would {operation} '{entry.Id}', and no pack of this set declares a def called that",
                entry);
        return told with { Ids = [.. told.Ids, operation] };
    }

    // A def ID means one thing across a pack set, so an entry that calls it something else is naming the
    // wrong ID rather than changing what kind of thing it is (goal.md, "Agents decide").
    private bool OfAnotherType(DefEntry entry, DeclaredDef standing)
    {
        if (entry.TypeId == standing.TypeId)
        {
            return false;
        }

        _faults.Add(Fault(
            ContentErrorKind.WrongFieldType,
            entry.Where,
            $"'{entry.Id}' is a '{standing.TypeId}' where it was declared, and this entry calls it a "
            + $"'{entry.TypeId}': an entry changes a def of the type the def already is",
            entry) with
        { Also = standing.Fields.Where });
        return true;
    }

    // In the order the entries were read, so a def's place in the result is where the pack that declared it
    // put it and no dictionary's own order reaches the result.
    private List<DeclaredDef> InSlotOrder(List<DefEntry> entries)
    {
        var defs = new List<DeclaredDef>(_now.Count);
        foreach (var entry in entries)
        {
            if (entry.Slot >= 0 && _now.TryGetValue(entry.Id, out var def) && def.Slot == entry.Slot)
            {
                defs.Add(def);
            }
        }

        return defs;
    }

    private static ContentError Fault(
        ContentErrorKind kind, ContentLocation where, string message, DefEntry entry) =>
        new(kind, ContentStage.Resolving, where, message)
        {
            Ids = [entry.TypeId.ToString(), entry.Id.ToString()],
        };
}
