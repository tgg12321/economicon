// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Reading a pack set's def files: which files hold defs, what one file parses to, and what each entry
/// of it claims and was checked to. Everything here is the binding stage, so every fault it reports
/// names the place in the file that wrote it; what the entries resolve to once every one of them is
/// read is worked out in <see cref="DefSet"/> itself.
/// </summary>
public sealed partial class DefSet
{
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

        // One list entry and one claim per def of the file, so the collections of a 20,000-def load are
        // sized once instead of doubling their way up: every doubling above about 1,200 defs allocates on the
        // large object heap, and those allocations are what turn a collection into a full gen2 pass (T13).
        entries.EnsureCapacity(entries.Count + all.ChildCount);
        found.EnsureCapacity(found.Count + all.ChildCount);
        claimed.EnsureCapacity(claimed.Count + all.ChildCount);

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

        if (NamedBy(binder, written, ReservedFieldNames.IdInBytes, ReservedFieldNames.Id, [typeId.ToString()], faults)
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

        // A def's own fields are the entry itself only when the entry declares one; beside an operation they
        // belong in its body, and every one written there is reported at its own line.
        if (operation.Kind != DefOperation.Declare)
        {
            NoFieldBesideTheOperation(written, operation, typeId, id, faults);
        }

        var parentField = Named(written, ReservedFieldNames.ParentInBytes);
        var inherits = parentField.Kind == ContentValueKind.Member;
        var parent = inherits ? ParentNamedBy(binder, parentField, operation, typeId, id, faults) : null;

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

        entries.Add(new DefEntry(whole ?? new DefIdentity(typeId, id, operation.Body.Where),
            operation.Kind, operation.Body.RecordSource, written.Where.Line, written.Where.Column, parent, slot));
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
    /// Whether a def or an operation of this pack has already claimed this ID, reporting both places it was
    /// claimed when it has. The repeat is not applied: which of two things of one name was meant is not
    /// knowable (questions.md, A6 of work/m3-defs-binding), so guessing at one is how a pack behaves
    /// differently from what its author saw. The first of the two stays and spares a second pass over the
    /// pack: no def of a faulted set is ever loaded (<see cref="ContentLoad"/>), but the checks after the
    /// load do run over it, so each of them reports what the first of the two asked for and nothing of the
    /// repeat (work/engine-audio/questions.md, A4). The def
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
